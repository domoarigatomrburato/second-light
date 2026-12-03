using SecondLight.Core.Platform;

namespace SecondLight.Core.Library.Emulators;

/// <summary>
/// The executables in a search root and two levels of folders below it, for one search of every root: a folder two roots
/// share is listed once, and each root still counts it towards its own cap.
/// </summary>
internal sealed class EmulatorWalk
{
    // A drive's root and Program Files hold hundreds of folders, each with a few more: this covers
    // them on a real machine and keeps a root full of ROM folders from turning into a crawl.
    private static readonly WalkBounds _bounds = new(MaxDepth: 2, MaxFolders: 2000);

    // Links are not followed: one can point back up the tree or at another drive.
    private static readonly EnumerationOptions _listing = new() { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };

    private readonly Dictionary<string, WalkListing<string>> _listed = [with(StringComparer.Ordinal)];

    /// <summary>
    /// Every <c>.exe</c> directly in <paramref name="root"/> and in its folders down to two levels,
    /// level by level, skipping folders whose name starts with a dot and stopping after
    /// 2000 folders. A folder that cannot be listed is skipped.
    /// </summary>
    public List<string> Executables(string root, CancellationToken cancellationToken) =>
        FolderWalk.Run(root, _bounds, Listed, (_, _, child) => !Path.GetFileName(child).StartsWith('.', StringComparison.Ordinal), _ => true, cancellationToken).Matches;

    private WalkListing<string> Listed(string folder)
    {
        if (!_listed.TryGetValue(folder, out WalkListing<string>? listing))
        {
            listing = List(folder);
            _listed[folder] = listing;
        }

        return listing;
    }

    // One listing per folder: its .exe files and its subfolders, each sorted by name.
    private static WalkListing<string> List(string folder)
    {
        List<string> executables = [];
        List<string> subfolders = [];
        try
        {
            foreach (FileSystemInfo entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", _listing))
            {
                if (entry is DirectoryInfo)
                {
                    subfolders.Add(Path.Join(folder, entry.Name));
                }
                else if (entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    executables.Add(Path.Join(folder, entry.Name));
                }
            }
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            return new([], []);
        }

        executables.Sort(StringComparer.OrdinalIgnoreCase);
        subfolders.Sort(StringComparer.OrdinalIgnoreCase);
        return new(executables, subfolders);
    }
}
