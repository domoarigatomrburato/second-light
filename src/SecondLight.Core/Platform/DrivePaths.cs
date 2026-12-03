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

    /// <summary>The subfolders of a folder, sorted by name; none when it cannot be listed.</summary>
    public static IReadOnlyList<string> Subfolders(string folder) => Sorted(folder, Directory.EnumerateDirectories);

    /// <summary>The files directly in a folder, sorted by name; none when it cannot be listed.</summary>
    public static IReadOnlyList<string> Files(string folder) => Sorted(folder, Directory.EnumerateFiles);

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

    private static List<string> Sorted(string folder, Func<string, IEnumerable<string>> enumerate)
    {
        try
        {
            List<string> entries = [.. enumerate(folder)];
            entries.Sort(StringComparer.OrdinalIgnoreCase);
            return entries;
        }
        catch (Exception e) when (IsNotThere(e))
        {
            return [];
        }
    }
}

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
