using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>A game an update replaces runtimes of: its folders and record as read, the files to replace and NVIDIA's newest.</summary>
/// <param name="GameFolder">The game folder, full.</param>
/// <param name="InstallFolder">The install folder, full, where the record is.</param>
/// <param name="Game">The game, as the library read it.</param>
/// <param name="Recorded">The folder's record past the guards.</param>
/// <param name="Replaced">The files to replace, as step 2 read them.</param>
/// <param name="Newest">NVIDIA's newest, pinned for the run.</param>
internal sealed record UpdateTarget(string GameFolder, string InstallFolder, GameEntry Game, RecordedInstall? Recorded, IReadOnlyList<GameRuntime> Replaced, RuntimeStamps Newest);

/// <summary>
/// The update's plan (dlss-updates.md, "Update, one game", step 5): one placed file per runtime replaced, NVIDIA's, class
/// <c>component</c>, of the DLSS update layer; every other DLSS update entry kept as it is but one whose file and backup are
/// both gone, dropped with its line; the DLSS 5 install's entries and parts kept without being named.
/// </summary>
internal static class UpdatePlans
{
    /// <summary>
    /// The plan over <paramref name="gathered"/>, each family's file in the cache, its facts as <paramref name="known"/> reads them,
    /// and the lines of the entries it drops.
    /// </summary>
    /// <exception cref="IOException">A gathered file cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<(InstallPlan Plan, IReadOnlyList<string> Dropped)> PlanAsync(UpdateTarget target, IReadOnlyDictionary<RuntimeFamily, string> gathered, GatheredFacts known, string toolVersion, ILogger logger, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<RuntimeFamily, FileFacts> facts = await FactsAsync(gathered, known, cancellationToken);
        (IReadOnlyList<KeepEntry> kept, IReadOnlyList<string> dropped) = KeptEntries.Of(target, logger);
        PlanStep[] steps = [.. Placed(target, gathered, facts), .. kept];
        return (Plan(target, steps, toolVersion), dropped);
    }

    // A DLSS update plan: no replay, no components; the game's executable added to those the record lists.
    private static InstallPlan Plan(UpdateTarget target, IReadOnlyList<PlanStep> steps, string toolVersion)
    {
        string[] executables = target.Game.Executable is { } executable ? [Path.GetFileName(executable)] : [];
        return new(
            target.GameFolder,
            target.InstallFolder,
            new PlanHeader(toolVersion, executables, null, new Dictionary<string, string>(), [], [], []),
            [new PlanGroup(Texts.Text("DlssUpdateStep"), steps)])
        {
            Kind = PlanKind.DlssUpdate,
        };
    }

    // NVIDIA's file of its family placed over each runtime replaced.
    private static IEnumerable<PlanStep> Placed(UpdateTarget target, IReadOnlyDictionary<RuntimeFamily, string> gathered, IReadOnlyDictionary<RuntimeFamily, FileFacts> facts) =>
        target.Replaced.Select(file => new PlaceFile(file.Path, EntryClass.Component, facts[file.Family], new CachedSource(gathered[file.Family])));

    // NVIDIA's file of each family, read once whatever the copies it replaces.
    private static async Task<IReadOnlyDictionary<RuntimeFamily, FileFacts>> FactsAsync(IReadOnlyDictionary<RuntimeFamily, string> gathered, GatheredFacts known, CancellationToken cancellationToken)
    {
        Dictionary<RuntimeFamily, FileFacts> facts = [];
        foreach ((RuntimeFamily family, string source) in gathered)
        {
            facts[family] = await known.OfAsync(source, cancellationToken);
        }

        return facts;
    }
}

/// <summary>
/// The facts of NVIDIA's files in the download cache, each hashed once for as long as it is the same file: remembered by its path
/// with its length and last write time, so update all hashes them once per pass rather than once per game.
/// </summary>
internal sealed class GatheredFacts
{
    private readonly Dictionary<string, (long Length, DateTime Written, FileFacts Facts)> _known = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The facts of the file at <paramref name="path"/>, hashed unless the same file was already.</summary>
    /// <exception cref="IOException">The file is gone, or cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<FileFacts> OfAsync(string path, CancellationToken cancellationToken)
    {
        string full = Path.GetFullPath(path);
        FileInfo file = new(full);
        (long length, DateTime written) = (file.Length, file.LastWriteTimeUtc);
        if (_known.TryGetValue(full, out (long Length, DateTime Written, FileFacts Facts) known) && known.Length == length && known.Written == written)
        {
            return known.Facts;
        }

        // The file is there: its length was just read.
        FileFacts facts = (await FileFacts.OfAsync(full, cancellationToken))!;
        _known[full] = (length, written, facts);
        return facts;
    }
}

/// <summary>The DLSS update's other entries in the update's plan.</summary>
internal static class KeptEntries
{
    /// <summary>Every other DLSS update entry inside the game folder kept, but one whose file and backup are both gone, dropped with its line.</summary>
    public static (IReadOnlyList<KeepEntry> Kept, IReadOnlyList<string> Dropped) Of(UpdateTarget target, ILogger logger)
    {
        HashSet<string> replaced = Replaced(target);
        List<KeepEntry> kept = [];
        List<string> dropped = [];
        foreach ((string full, Prior prior) in PriorInstall.Of(target.Recorded, new(target.GameFolder), logger).Own(RecordLayer.DlssUpdate))
        {
            RecordEntry entry = prior.Entry;
            if (replaced.Contains(entry.Path))
            {
                continue;
            }

            if (BothGone(full, entry))
            {
                dropped.Add(Texts.Format("DlssBothGone", entry.Path));
            }
            else
            {
                kept.Add(new(entry.Path));
            }
        }

        return (kept, dropped);
    }

    private static HashSet<string> Replaced(UpdateTarget target) => [with(RecordPaths.Comparer), .. target.Replaced.Select(file => file.Path)];

    // An entry whose file and backup are both gone: nothing of the game's is left to keep.
    private static bool BothGone(string full, RecordEntry entry) =>
        !File.Exists(full) && (entry.Original is not { } original || !File.Exists(RecordPaths.BackupOf(full, original.Backup)));
}
