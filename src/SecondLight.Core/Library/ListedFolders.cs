namespace SecondLight.Core.Library;

/// <summary>
/// The subfolders each folder of a walk held, links included, so asking whether one is there reads the disk only for a
/// link (which may lead nowhere) or a folder the walk did not list.
/// </summary>
internal sealed class ListedFolders
{
    // By the listed folder as the walk spelled it, then each subfolder's name and whether it is a link.
    private readonly Dictionary<string, Dictionary<string, bool>> _byFolder = [with(StringComparer.Ordinal)];

    public void Add(string folder, IEnumerable<DirectoryInfo> subfolders) =>
        _byFolder[folder] = subfolders.ToDictionary(sub => sub.Name, sub => sub.Attributes.HasFlag(FileAttributes.ReparsePoint), StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a folder is at <paramref name="path"/>, as <see cref="Directory.Exists"/> says.</summary>
    public bool Exists(string path) =>
        Path.GetDirectoryName(path) is { } parent && _byFolder.TryGetValue(parent, out Dictionary<string, bool>? subfolders)
            ? subfolders.TryGetValue(Path.GetFileName(path), out bool link) && (!link || Directory.Exists(path))
            : Directory.Exists(path);
}
