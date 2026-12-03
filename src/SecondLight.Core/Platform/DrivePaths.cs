using System.IO.Enumeration;

namespace SecondLight.Core.Platform;

/// <summary>
/// Tests and lists folders on a drive path, where an I/O error means "not there": a card reader with
/// no card or a locked volume raises one from a plain test, and must not take a whole source down.
/// </summary>
internal static class DrivePaths
{
    /// <summary>Whether <paramref name="path"/> is an absolute path to an existing directory.</summary>
    public static bool IsDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return Path.IsPathFullyQualified(path) && Directory.Exists(path);
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return false;
        }
    }

    /// <summary>Whether <paramref name="path"/> is an existing file.</summary>
    public static bool IsFile(string path)
    {
        try
        {
            return File.Exists(path);
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return false;
        }
    }

    // As Directory.EnumerateFiles lists with no options: hidden and system entries included, a folder it may not read an error.
    private static readonly EnumerationOptions _everything = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    // Every entry of one folder shares its spelling up to the name, so the ordinal order of the paths is that of the names.
    private static readonly StringComparer _byName = StringComparer.Ordinal;

    /// <summary>The subfolders of a folder, sorted by name ignoring case; none when it cannot be listed.</summary>
    public static IReadOnlyList<string> Subfolders(string folder) =>
        List(folder, static (ref entry) => entry.IsDirectory, _everything, StringComparer.OrdinalIgnoreCase, CancellationToken.None);

    /// <summary>The files directly in a folder, sorted by name ignoring case; none when it cannot be listed.</summary>
    public static IReadOnlyList<string> Files(string folder) =>
        List(folder, static (ref entry) => !entry.IsDirectory, _everything, StringComparer.OrdinalIgnoreCase, CancellationToken.None);

    /// <summary>The files directly in a folder, in ordinal name order; none when it cannot be listed.</summary>
    public static IReadOnlyList<string> FilesByName(string folder, CancellationToken cancellationToken) =>
        List(folder, static (ref entry) => !entry.IsDirectory, _everything, _byName, cancellationToken);

    /// <summary>The first <paramref name="limit"/> subfolders of a folder in ordinal name order, sorted before the limit applies as the reference did.</summary>
    public static IReadOnlyList<string> FoldersByName(string folder, int limit, CancellationToken cancellationToken) =>
        List(folder, static (ref entry) => entry.IsDirectory, _everything, _byName, cancellationToken) is var folders && folders.Count > limit ? folders[..limit] : folders;

    /// <summary>
    /// <see cref="FilesByName"/> and, from the same listing, the subfolders that are not links (symbolic links, junctions: one
    /// can point back up the tree or at another drive), in ordinal name order; an unlistable folder gives neither.
    /// </summary>
    public static FolderEntries EntriesByName(string folder, CancellationToken cancellationToken)
    {
        List<Entry> entries = Entries(folder, static (ref entry) => !entry.IsDirectory || !entry.Attributes.HasFlag(FileAttributes.ReparsePoint), _everything, _byName, cancellationToken);
        return new([.. entries.Where(entry => !entry.IsFolder).Select(entry => entry.Path)], [.. entries.Where(entry => entry.IsFolder).Select(entry => entry.Path)]);
    }

    /// <summary>
    /// The files directly in a folder, sorted by name: none when no folder is there (nothing at its path, or a file); null when the
    /// folder may be there and cannot be listed, which is never the same as an empty folder.
    /// </summary>
    public static IReadOnlyList<string>? ListedFiles(string folder)
    {
        try
        {
            List<string> entries = [.. Directory.EnumerateFiles(folder)];
            entries.Sort(StringComparer.OrdinalIgnoreCase);
            return entries;
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return PresenceOf(folder) == FilePresence.Present ? [] : null;
        }
    }

    /// <summary>Whether a file is at <paramref name="path"/>: unknown when the drive cannot say (denied, not ready), never absent then.</summary>
    public static FilePresence PresenceOf(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.Directory) ? FilePresence.Absent : FilePresence.Present;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return FilePresence.Absent;
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return FilePresence.Unknown;
        }
    }

    /// <summary>Whether an exception from a file system call is the way an absent or unready drive fails.</summary>
    public static bool IsNotThere(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;

    private static List<string> List(
        string folder, FileSystemEnumerable<Entry>.FindPredicate include, EnumerationOptions options, IComparer<string> order, CancellationToken cancellationToken) =>
        Entries(folder, include, options, order, cancellationToken).ConvertAll(entry => entry.Path);

    private static List<Entry> Entries(
        string folder, FileSystemEnumerable<Entry>.FindPredicate include, EnumerationOptions options, IComparer<string> order, CancellationToken cancellationToken)
    {
        List<Entry> entries = [];
        try
        {
            FileSystemEnumerable<Entry> listing = new(folder, static (ref entry) => new Entry(entry.ToSpecifiedFullPath(), entry.IsDirectory), options) { ShouldIncludePredicate = include };
            foreach (Entry entry in listing)
            {
                cancellationToken.ThrowIfCancellationRequested();
                entries.Add(entry);
            }
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return [];
        }

        entries.Sort((a, b) => order.Compare(a.Path, b.Path));
        return entries;
    }

    private readonly record struct Entry(string Path, bool IsFolder);
}

/// <summary>The files directly in a folder and its subfolders that are not links, each in ordinal name order.</summary>
internal sealed record FolderEntries(IReadOnlyList<string> Files, IReadOnlyList<string> RealFolders);

/// <summary>Whether a file is at a path, as far as the drive can say.</summary>
internal enum FilePresence
{
    /// <summary>No file is there: nothing at the path, or a folder.</summary>
    Absent,

    /// <summary>A file is there.</summary>
    Present,

    /// <summary>The drive could not say (access denied, not ready): never taken for absent.</summary>
    Unknown,
}
