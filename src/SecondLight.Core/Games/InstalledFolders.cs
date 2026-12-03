using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.Games;

/// <summary>The install folders the tool wrote to, as the per-game state lists them.</summary>
internal static class InstalledFolders
{
    /// <summary>
    /// The first install folder at or below <paramref name="gameFolder"/>, in the store's sorted order, that holds a readable
    /// record, spelled below <paramref name="gameFolder"/> as given; null when none does. The store keeps each folder as its
    /// identity resolves it (links followed), so the game folder is compared in that form.
    /// </summary>
    /// <param name="store">The per-game state.</param>
    /// <param name="records">Reads each folder's record.</param>
    /// <param name="gameFolder">The game folder, full.</param>
    /// <param name="cancellationToken">Stops the record reads.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<string?> FirstBelowAsync(GameStateStore store, IInstallRecords records, string gameFolder, CancellationToken cancellationToken)
    {
        string resolved = GameIdentity.Of(gameFolder).Folder;
        foreach (IReadOnlyList<string> parts in store.Folders().Select(folder => PathParts.RelativeParts(resolved, folder)).OfType<IReadOnlyList<string>>())
        {
            string below = Path.Join([gameFolder, .. parts]);
            if (await records.FindAsync(below, cancellationToken) is { Record: not null })
            {
                return below;
            }
        }

        return null;
    }

    /// <summary>The install folders the store lists that hold a readable record, full, in the store's sorted order.</summary>
    /// <param name="store">The per-game state.</param>
    /// <param name="records">Reads each folder's record.</param>
    /// <param name="cancellationToken">Stops the record reads.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<string>> WithRecordAsync(GameStateStore store, IInstallRecords records, CancellationToken cancellationToken)
    {
        List<string> recorded = [];
        foreach (string folder in store.Folders().Select(PathParts.FullFolder))
        {
            if (await records.FindAsync(folder, cancellationToken) is { Record: not null })
            {
                recorded.Add(folder);
            }
        }

        return recorded;
    }
}
