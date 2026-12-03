using SecondLight.Core.Library.Stores;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Library;

/// <summary>Builds the library: every source asked, each new game read, one entry per game.</summary>
public static class Scanner
{
    /// <summary>
    /// A full scan when <see cref="ScanRequest.Known"/> is null: every source, every game read, then
    /// the folders added by hand. A quick scan otherwise: the full-scan-only sources are skipped, a
    /// known game is kept as it was read while it is still there, and only folders not seen before
    /// are read. One failing source is a note, not the end of the scan. Games are read one at a time,
    /// on the calling thread, so call it from a background thread.
    /// </summary>
    public static async Task<LibraryScan> ScanAsync(ScanRequest request, IProgress<ScanProgress>? progress, CancellationToken cancellationToken)
    {
        List<LibraryNote> notes = [];
        PathResolver resolver = new();
        ScanPlan plan = await ScanPlan.MakeAsync(request, resolver, progress, notes, cancellationToken);
        Reader reader = new(request.Reading, request.Clock, progress, notes, plan.ToRead.Count + plan.HandAdded.Count);
        List<GameEntry> games = [.. plan.Kept, .. await reader.ReadAllAsync(plan.ToRead, plan.HandAdded, cancellationToken)];
        return new LibraryScan(LibraryOrder.Arrange(games, request.Reading.Choices, resolver), notes);
    }

    // Reads the games one at a time, in order, reporting and timing each.
    private sealed class Reader(GameReading context, TimeProvider clock, IProgress<ScanProgress>? progress, List<LibraryNote> notes, int total)
    {
        private int _number;

        public async Task<List<GameEntry>> ReadAllAsync(IReadOnlyList<StoreGame> listed, IReadOnlyList<string> handAdded, CancellationToken cancellationToken)
        {
            List<GameEntry> games = [];
            foreach (StoreGame found in listed)
            {
                games.Add((await ReadAsync(found.Name, async token => await GameReader.ReadAsync(found, context, token), cancellationToken))!.Entry);
            }

            // A remembered folder that no longer holds an executable is left out without a word.
            foreach (string folder in handAdded)
            {
                if (await ReadAsync(Path.GetFileName(folder), token => ManualGames.ReadFolderAsync(folder, context, token), cancellationToken) is { } read)
                {
                    games.Add(read.Entry);
                }
            }

            return games;
        }

        private async Task<GameRead?> ReadAsync(string name, Func<CancellationToken, Task<GameRead?>> read, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new ReadingGame(++_number, total, name));
            return await TimedRead.RunAsync(clock, notes, () => read(cancellationToken));
        }
    }
}
