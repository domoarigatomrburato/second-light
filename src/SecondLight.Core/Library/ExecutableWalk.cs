using System.Collections.Frozen;
using System.IO.Enumeration;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Library;

/// <summary>
/// Lists the <c>.exe</c> files of a game folder: breadth first, children in name order, so the
/// shallow files are always seen first and the same tree always gives the same answer.
/// </summary>
internal static class ExecutableWalk
{
    private static readonly WalkBounds _bounds = new(MaxDepth: 5, MaxFolders: 6000, MaxMatches: 400);

    // Redistributables, anti-cheat, extras and data folders hold no game; "host64" is where our own
    // install puts the 32-bit feeder helper. Any folder starting with '.' is skipped as well.
    private static readonly FrozenSet<string> _skipped = KnownFiles.Set(
        "_commonredist", "commonredist", "redist", "redistributable", "redistributables", "directx", "dotnet",
        "vcredist", "vc_redist", "easyanticheat", "easyanticheat_eos", "battleye", "punkbuster", "installers",
        "installer", "prerequisites", "prereq", "support", "docs", "manual", "soundtrack", "artbook", "extras",
        "dxsetup", "crashreportclient", "epicwebhelper", "thirdparty", "steamvr", "openvr", "__installer",
        "dotnetfx", "movies", "content", "data", "assets", "textures", RecordNames.HelperFolder);

    // Hidden and system entries are executables and folders like any other.
    private static readonly EnumerationOptions _listing = new() { AttributesToSkip = 0 };

    private static readonly Comparer<FileSystemInfo> _byName = Comparer<FileSystemInfo>.Create((a, b) =>
        StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name) is var order and not 0 ? order : string.CompareOrdinal(a.Name, b.Name));

    /// <summary>
    /// The executables found, the folders listed, and whether a cap ended the walk with something left unseen; with the
    /// subfolders each listed folder held.
    /// </summary>
    public static (WalkResult<FileInfo> Walk, ListedFolders Listed) Run(string folder, CancellationToken cancellationToken)
    {
        ListedFolders listed = new();
        WalkResult<FileInfo> walk = FolderWalk.Run(folder, _bounds, path => List(path, listed), (_, _, child) => Enters(Path.GetFileName(child)), IsExecutable, cancellationToken);
        return (walk, listed);
    }

    private static bool IsExecutable(FileInfo file) => file.Name.Length > ".exe".Length;

    private static bool Enters(string name) => !name.StartsWith('.', StringComparison.Ordinal) && !_skipped.Contains(name);

    private static WalkListing<FileInfo> List(string path, ListedFolders listed)
    {
        List<FileSystemInfo> entries = Entries(path);
        entries.Sort(_byName);
        DirectoryInfo[] folders = [.. entries.OfType<DirectoryInfo>()];
        listed.Add(path, folders.Select(folder => (folder.Name, IsLink(folder))));
        return new([.. entries.OfType<FileInfo>()], [.. folders.Where(folder => !IsLink(folder)).Select(folder => folder.FullName)]);
    }

    private static bool IsLink(FileSystemInfo entry) => entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    // Only folders and .exe files are listed. A folder that cannot be listed (access denied, an I/O
    // error, gone) is skipped, never fatal.
    private static List<FileSystemInfo> Entries(string path)
    {
        try
        {
            FileSystemEnumerable<FileSystemInfo> folderAndExecutables = new(path, (ref entry) => entry.ToFileSystemInfo(), _listing)
            {
                ShouldIncludePredicate = (ref entry) => entry.IsDirectory || entry.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase),
            };
            return [.. folderAndExecutables];
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            return [];
        }
    }
}
