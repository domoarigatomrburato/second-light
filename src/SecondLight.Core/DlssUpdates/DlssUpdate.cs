using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>What the caller asks of one game's update.</summary>
/// <param name="Game">The game, as the library read it.</param>
/// <param name="Families">The families to update; every family when empty.</param>
/// <param name="AllowAntiCheat">Whether the person chose "update anyway" for a game that ships an anti-cheat.</param>
/// <param name="AllowKept">Whether the person chose "update anyway" for a game marked "keep its own".</param>
public sealed record DlssUpdateRequest(GameEntry Game, IReadOnlyCollection<RuntimeFamily> Families, bool AllowAntiCheat, bool AllowKept);

/// <summary>
/// The update of one game's runtimes to NVIDIA's newest (dlss-updates.md, "Update, one game", steps 1 to 9, in that order): an
/// install transaction of the DLSS update layer, which commits whole or rolls back whole. The first step that says no stops it.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
/// <param name="stamps">NVIDIA's newest, by the versions stamped in its files.</param>
/// <param name="runtimes">The run's list of NVIDIA's runtimes, whose tag the stamps pinned.</param>
/// <param name="files">Fetches NVIDIA's files through the download cache, checked.</param>
/// <param name="settings">The person's settings: the games marked "keep its own".</param>
internal sealed class DlssUpdate(DlssJobParts parts, NvidiaStamps stamps, NvidiaRuntimes runtimes, ComponentFiles files, SettingsStore settings)
{
    /// <summary>Runs the update of <paramref name="request"/>'s game, its families each named (none is not every one here).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<DlssUpdateOutcome> RunAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        string gameFolder = RecordPaths.Folder(request.Game.Folder);
        string installFolder = request.Game.RecordFolder;
        (RecordedInstall? recorded, DlssRefusal? refused) = await new UpdateGuards(parts, settings).CheckAsync(request, gameFolder, installFolder, cancellationToken);
        if (refused is not null)
        {
            return new() { Refusal = refused };
        }

        (DlssUpdateOutcome decided, IReadOnlyList<GameRuntime> replaced) = await DecideAsync(request.Families, gameFolder, installFolder, recorded, cancellationToken);
        return replaced.Count == 0
            ? decided
            : await ReplaceAsync(new(gameFolder, installFolder, request.Game, recorded, replaced, decided.Newest!), decided, progress, cancellationToken);
    }

    // Steps 2 to 4: the game's files read live and kept to the families asked, NVIDIA's newest, each file decided.
    private async Task<(DlssUpdateOutcome Decided, IReadOnlyList<GameRuntime> Replaced)> DecideAsync(IReadOnlyCollection<RuntimeFamily> families, string gameFolder, string installFolder, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        IReadOnlyList<GameRuntime> asked = await AskedAsync(families, gameFolder, installFolder, recorded, cancellationToken);
        RuntimeStamps? newest = asked.Count == 0 ? null : (await stamps.GetAsync(cancellationToken)).Newest;
        return newest is null
            ? (new() { Refusal = asked.Count == 0 ? new(DlssRefusalKind.Nothing, Texts.Text("DlssUpdateNoneFound")) : new(DlssRefusalKind.Offline, Texts.Text("DlssUpdateOffline")) }, [])
            : UpdateDecisions.Decide(asked, newest);
    }

    // Step 2: the game's files read live, those of the families asked.
    private async Task<IReadOnlyList<GameRuntime>> AskedAsync(IReadOnlyCollection<RuntimeFamily> families, string gameFolder, string installFolder, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        [.. (await RuntimeStateReader.ReadAsync(gameFolder, installFolder, recorded, parts.Logger, cancellationToken)).Files.Where(file => families.Contains(file.Family))];

    // Steps 5 to 9: NVIDIA's files gathered, the targets read again, the plan checked and run as one transaction.
    private async Task<DlssUpdateOutcome> ReplaceAsync(UpdateTarget target, DlssUpdateOutcome decided, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<RuntimeFamily, string> gathered, DlssRefusal? stopped) = await GatherAsync(target, cancellationToken);
        if (stopped is not null)
        {
            return decided with { Refusal = stopped };
        }

        (InstallPlan plan, IReadOnlyList<string> dropped) = await UpdatePlans.PlanAsync(target, gathered, parts.ToolVersion, parts.Logger, cancellationToken);
        (RecordedInstall? recorded, DlssRefusal? blocked) = await new UpdateChecks(parts).CheckAsync(target, plan, cancellationToken);
        return blocked is not null
            ? decided with { Refusal = blocked }
            : await new UpdateTransaction(parts).RunAsync(new(target, plan, dropped), recorded, decided, progress, cancellationToken);
    }

    // Steps 6 and 7: NVIDIA's files in the cache, then each target read again.
    private async Task<(IReadOnlyDictionary<RuntimeFamily, string> Gathered, DlssRefusal? Stopped)> GatherAsync(UpdateTarget target, CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<RuntimeFamily, string> gathered, DlssRefusal? failed) = await new UpdateFiles(runtimes, files).GatherAsync(target.Replaced.Select(file => file.Family), cancellationToken);
        return (gathered, failed ?? await UpdateFiles.ChangedAsync(target.Replaced, cancellationToken));
    }
}

/// <summary>The update's transaction (step 8): install's, a failure rolling the game back whole, and the report of what it replaced.</summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateTransaction(DlssJobParts parts)
{
    /// <summary>Runs <paramref name="planned"/>'s plan over <paramref name="recorded"/>, the record just checked; <paramref name="decided"/> with what it replaced, or why it stopped.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the game was rolled back.</exception>
    public async Task<DlssUpdateOutcome> RunAsync(PlannedUpdate planned, RecordedInstall? recorded, DlssUpdateOutcome decided, IProgress<InstallProgress>? progress, CancellationToken cancellationToken) =>
        await parts.Transaction.RunAsync(planned.Plan, recorded, progress, cancellationToken) switch
        {
            InstallCommitted committed => await CommittedAsync(planned, decided, committed, cancellationToken),
            InstallFailed failure => decided with { Refusal = DlssJobParts.Failure(failure.Note, planned.Target.GameFolder, "DlssUpdateReplaceRefused") },
            InstallRefused refusedPlan => decided with { Refusal = DlssJobParts.Refused(refusedPlan) },
            var other => throw new InvalidOperationException($"an update does not end as {other}"),
        };

    // The entries the plan dropped are said only once the commit dropped them.
    private async Task<DlssUpdateOutcome> CommittedAsync(PlannedUpdate planned, DlssUpdateOutcome decided, InstallCommitted committed, CancellationToken cancellationToken) => decided with
    {
        Replaced = await UpdateDecisions.ReplacedAsync(parts.Records, planned.Target, cancellationToken),
        Notes = [.. planned.Dropped, .. committed.Notes, .. committed.Warnings],
    };
}

/// <summary>The update's plan and what it was made for.</summary>
/// <param name="Target">The files it replaces.</param>
/// <param name="Plan">The transaction's plan.</param>
/// <param name="Dropped">A line per record entry the plan drops (both gone, a superseded backup).</param>
internal sealed record PlannedUpdate(UpdateTarget Target, InstallPlan Plan, IReadOnlyList<string> Dropped);

/// <summary>The update's decisions per file (step 4) and its report (step 9).</summary>
internal static class UpdateDecisions
{
    /// <summary>Each file replaced or skipped with its reason; none to replace is the answer, with every reason.</summary>
    public static (DlssUpdateOutcome Decided, IReadOnlyList<GameRuntime> Replaced) Decide(IReadOnlyList<GameRuntime> asked, RuntimeStamps newest)
    {
        List<SkippedRuntime> skipped = [];
        List<GameRuntime> replaced = [];
        foreach (GameRuntime file in asked)
        {
            if (SkipReason(file, newest) is { } reason)
            {
                skipped.Add(new(file.Family, file.Path, reason));
            }
            else
            {
                replaced.Add(file);
            }
        }

        DlssUpdateOutcome decided = new()
        {
            Newest = newest,
            Skipped = skipped,
            Refusal = replaced.Count == 0 ? new(DlssRefusalKind.Nothing, Texts.Text("DlssUpdateNothingLeft")) : null,
        };
        return (decided, replaced);
    }

    private static string? SkipReason(GameRuntime file, RuntimeStamps newest) => file switch
    {
        { State: RuntimeState.Install } => Texts.Text("DlssSkipInstall"),
        { State: RuntimeState.Missing } => Texts.Text("DlssSkipMissing"),
        _ when newest.VersionOf(file.Family) is null => Texts.Text("DlssSkipNoBuild"),
        { Version.Length: 0 } => Texts.Text("DlssSkipNoVersion"),
        _ when !file.IsBehind(newest) => Texts.Format("DlssSkipCurrent", file.Version),
        _ => null,
    };

    /// <summary>
    /// Each file replaced, old and new, and whether this run backed up the game's own: the committed record's original is not the
    /// one the record had.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<ReplacedRuntime>> ReplacedAsync(InstallRecords records, UpdateTarget target, CancellationToken cancellationToken)
    {
        OwnedFiles before = new(target.Recorded);
        OwnedFiles after = new(await records.FindAsync(target.InstallFolder, cancellationToken));
        return [.. target.Replaced.Select(file => new ReplacedRuntime(file.Family, file.Path, file.Version, target.Newest.VersionOf(file.Family)!, BackedUp(before, after, file.FullPath)))];
    }

    private static bool BackedUp(OwnedFiles before, OwnedFiles after, string full) =>
        OriginalAt(after, full) is { } now && OriginalAt(before, full)?.Matches(now) != true;

    private static FileFacts? OriginalAt(OwnedFiles owned, string full) => owned.EntryAt(full) is { Layer: RecordLayer.DlssUpdate, Original: { } original } ? original.Facts : null;
}
