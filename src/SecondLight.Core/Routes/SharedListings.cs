using SecondLight.Core.Platform;

namespace SecondLight.Core.Routes;

/// <summary>
/// One listing of each folder for one read of a game: the runtime walk, the folders beside the executable and the Remix
/// search cover overlapping folders, and each folder is listed once between them. A folder is known by its path as spelled,
/// so every answer keeps the spelling it would have had alone.
/// </summary>
internal sealed class SharedListings
{
    private readonly Dictionary<string, FolderEntries> _listed = [with(StringComparer.Ordinal)];

    /// <summary>The files directly in <paramref name="folder"/>, in name order; none when it cannot be listed.</summary>
    public IReadOnlyList<string> Files(string folder, CancellationToken cancellationToken) => Of(folder, cancellationToken).Files;

    /// <summary>The subfolders of <paramref name="folder"/> that are not links, in name order.</summary>
    public IReadOnlyList<string> RealFolders(string folder, CancellationToken cancellationToken) => Of(folder, cancellationToken).RealFolders;

    public FolderEntries Of(string folder, CancellationToken cancellationToken)
    {
        if (!_listed.TryGetValue(folder, out FolderEntries? entries))
        {
            entries = DrivePaths.EntriesByName(folder, cancellationToken);
            _listed[folder] = entries;
        }

        return entries;
    }
}
