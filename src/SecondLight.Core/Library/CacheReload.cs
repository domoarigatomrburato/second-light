using SecondLight.Core.Library.Stores;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Library;

/// <summary>Brings a saved library back as a scan would find it today.</summary>
internal sealed class CacheReload(GameReading reading, TimeProvider clock)
{
    private readonly List<LibraryNote> _notes = [];

    /// <summary>
    /// A game whose folder is gone is dropped; one whose files changed, or whose executable Windows
    /// refuses to open, is read again; the rest come back as saved, with their emulator found again
    /// and the person's choices applied. Then one entry per executable, in the library's order;
    /// null when no game is left.
    /// </summary>
    public async Task<CachedLibrary?> RunAsync(IReadOnlyList<CachedEntry> saved, CancellationToken cancellationToken)
    {
        List<GameEntry> games = [];
        HashSet<GameEntry> readAgain = [with(ReferenceEqualityComparer.Instance)];
        foreach (CachedEntry game in saved)
        {
            GameEntry entry = game.ToEntry();
            var stamp = GameStamp.Of(entry);
            if (stamp.Folder is null)
            {
                continue;
            }

            if (!entry.Protected && stamp == game.Stamp)
            {
                games.Add(ExecutableFacts.Rederive(entry, reading.Choices.ForFolder(entry.Folder)));
            }
            else if (await ReadAgainAsync(entry, cancellationToken) is { } read)
            {
                games.Add(read);
                _ = readAgain.Add(read);
            }
        }

        List<GameEntry> arranged = Arranged(games);
        return arranged.Count == 0 ? null : new CachedLibrary(arranged, [.. arranged.Where(readAgain.Contains)], _notes);
    }

    // One entry per executable, with links resolved once for the whole reload.
    private List<GameEntry> Arranged(List<GameEntry> games) => LibraryOrder.Arrange(games, reading.Choices, new PathResolver());

    // A folder added by hand is read as a full scan reads a remembered folder, and left out when it
    // no longer holds an executable; any other game as its source listed it.
    private async Task<GameEntry?> ReadAgainAsync(GameEntry entry, CancellationToken cancellationToken)
    {
        GameRead? read = await TimedRead.RunAsync(clock, _notes, async () => entry.Source == GameSource.Manual
            ? await ManualGames.ReadFolderAsync(entry.Folder, reading, cancellationToken)
            : await GameReader.ReadAsync(GameReader.Listing(entry), reading, cancellationToken));
        return read?.Entry;
    }
}
