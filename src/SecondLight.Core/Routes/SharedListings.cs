using SecondLight.Core.Platform;

namespace SecondLight.Core.Routes;

/// <summary>
/// One listing of each folder for one read of a game: the runtime walk, the folders beside the executable and the Remix
/// search cover overlapping folders, and each folder is listed once between them. Its files are listed apart from its
/// subfolders, and only when asked: a skipped asset folder is probed for its subfolders alone and can hold hundreds of
/// thousands of files. A folder is known by its path as spelled, so every answer keeps the spelling it would have had alone.
/// </summary>
internal sealed class SharedListings
{
    private readonly Dictionary<string, IReadOnlyList<string>> _files = [with(StringComparer.Ordinal)];

    private readonly Dictionary<string, IReadOnlyList<string>> _folders = [with(StringComparer.Ordinal)];

    /// <summary>The files directly in <paramref name="folder"/>, in name order; none when it cannot be listed.</summary>
    public IReadOnlyList<string> Files(string folder, CancellationToken cancellationToken) =>
        Listed(_files, folder, DrivePaths.FilesByName, cancellationToken);

    /// <summary>The subfolders of <paramref name="folder"/> that are not links, in name order.</summary>
    public IReadOnlyList<string> RealFolders(string folder, CancellationToken cancellationToken) =>
        Listed(_folders, folder, DrivePaths.RealFoldersByName, cancellationToken);

    private static IReadOnlyList<string> Listed(
        Dictionary<string, IReadOnlyList<string>> listed, string folder, Func<string, CancellationToken, IReadOnlyList<string>> list, CancellationToken cancellationToken)
    {
        if (!listed.TryGetValue(folder, out IReadOnlyList<string>? entries))
        {
            entries = list(folder, cancellationToken);
            listed[folder] = entries;
        }

        return entries;
    }
}
