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
    /// <summary>The plan over <paramref name="gathered"/>, each family's file in the cache, and the lines of the entries it drops.</summary>
    /// <exception cref="IOException">A gathered file cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<(InstallPlan Plan, IReadOnlyList<string> Dropped)> PlanAsync(UpdateTarget target, IReadOnlyDictionary<RuntimeFamily, string> gathered, string toolVersion, ILogger logger, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<RuntimeFamily, FileFacts> facts = await FactsAsync(gathered, cancellationToken);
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
            Layer = RecordLayer.DlssUpdate,
        };
    }

    // NVIDIA's file of its family placed over each runtime replaced.
    private static IEnumerable<PlanStep> Placed(UpdateTarget target, IReadOnlyDictionary<RuntimeFamily, string> gathered, IReadOnlyDictionary<RuntimeFamily, FileFacts> facts) =>
        target.Replaced.Select(file => new PlaceFile(file.Path, EntryClass.Component, facts[file.Family], new CachedSource(gathered[file.Family])));

    // NVIDIA's file of each family, hashed once whatever the copies it replaces.
    private static async Task<IReadOnlyDictionary<RuntimeFamily, FileFacts>> FactsAsync(IReadOnlyDictionary<RuntimeFamily, string> gathered, CancellationToken cancellationToken)
    {
        Dictionary<RuntimeFamily, FileFacts> facts = [];
        foreach ((RuntimeFamily family, string source) in gathered)
        {
            facts[family] = (await FileFacts.OfAsync(source, cancellationToken))!;
        }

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
            if (replaced.Contains(RecordPaths.Key(entry.Path)))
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

    private static HashSet<string> Replaced(UpdateTarget target) => [with(StringComparer.OrdinalIgnoreCase), .. target.Replaced.Select(file => RecordPaths.Key(file.Path))];

    // An entry whose file and backup are both gone: nothing of the game's is left to keep.
    private static bool BothGone(string full, RecordEntry entry) =>
        !File.Exists(full) && (entry.Original is not { } original || !File.Exists(RecordPaths.BackupOf(full, original.Backup)));
}
