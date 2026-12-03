namespace SecondLight.Core.Library;

/// <summary>
/// The subfolders each folder of a walk held, links included, so asking whether one is there reads the disk only for a
/// link (which may lead nowhere), a name in another case, or a folder the walk did not list.
/// </summary>
internal sealed class ListedFolders
{
    // By the listed folder as the walk spelled it, then each subfolder's name as listed and whether it is a link. Names are
    // exact: a case-sensitive folder can hold two that differ only in case.
    private readonly Dictionary<string, Dictionary<string, bool>> _byFolder = [with(StringComparer.Ordinal)];

    public void Add(string folder, IEnumerable<(string Name, bool IsLink)> subfolders)
    {
        Dictionary<string, bool> names = [with(StringComparer.Ordinal)];
        foreach ((string name, bool isLink) in subfolders)
        {
            _ = names.TryAdd(name, isLink);
        }

        _byFolder[folder] = names;
    }

    /// <summary>Whether a folder is at <paramref name="path"/>, as <see cref="Directory.Exists"/> says.</summary>
    public bool Exists(string path) =>
        Path.GetDirectoryName(path) is { } parent
        && _byFolder.TryGetValue(parent, out Dictionary<string, bool>? subfolders)
        && subfolders.TryGetValue(Path.GetFileName(path), out bool link)
            ? !link || Directory.Exists(path)
            : Directory.Exists(path);
}
