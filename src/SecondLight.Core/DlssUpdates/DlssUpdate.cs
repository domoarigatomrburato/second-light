using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>What the caller asks of one game's update.</summary>
/// <param name="Game">The game, as the library read it.</param>
/// <param name="Families">The families to update; every family when empty.</param>
/// <param name="AllowAntiCheat">Whether the person chose "update anyway" for a game that ships an anti-cheat.</param>
public sealed record DlssUpdateRequest(GameEntry Game, IReadOnlyCollection<RuntimeFamily> Families, bool AllowAntiCheat);

/// <summary>
/// The update of one game's runtimes to NVIDIA's newest (dlss-updates.md, "Update, one game", steps 1 to 9, in that order): an
/// install transaction of the DLSS update layer, which commits whole or rolls back whole. The first step that says no stops it.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
/// <param name="stamps">NVIDIA's newest, by the versions stamped in its files.</param>
/// <param name="runtimes">The run's list of NVIDIA's runtimes, whose tag the stamps pinned.</param>
/// <param name="files">Fetches NVIDIA's files through the download cache, checked.</param>
internal sealed class DlssUpdate(DlssJobParts parts, NvidiaStamps stamps, NvidiaRuntimes runtimes, ComponentFiles files)
{
    /// <summary>Runs the update of <paramref name="request"/>'s game.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<DlssUpdateOutcome> RunAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        string gameFolder = RecordPaths.Folder(request.Game.Folder);
        string installFolder = Path.GetFullPath(request.Game.RecordFolder);
        (RecordedInstall? recorded, DlssRefusal? refused) = await new UpdateGuards(parts).CheckAsync(request, gameFolder, installFolder, cancellationToken);
        if (refused is not null)
        {
            return new() { Refusal = refused };
        }

        (DlssUpdateOutcome decided, UpdateTarget? target) = await DecideAsync(request, new(gameFolder, installFolder, request.Game, recorded, [], null!), cancellationToken);
        return target is null ? decided : await ReplaceAsync(target, decided, progress, cancellationToken);
    }

    // Steps 2 to 4: the game's files read live and kept to the families asked, NVIDIA's newest, each file decided.
    private async Task<(DlssUpdateOutcome Decided, UpdateTarget? Target)> DecideAsync(DlssUpdateRequest request, UpdateTarget game, CancellationToken cancellationToken)
    {
        GameRuntime[] asked = await AskedAsync(request, game, cancellationToken);
        RuntimeStamps? newest = asked.Length == 0 ? null : (await stamps.GetAsync(cancellationToken)).Newest;
        if (newest is null)
        {
            return (new() { Refusal = asked.Length == 0 ? new(DlssRefusalKind.Nothing, Texts.Text("DlssUpdateNoneFound")) : new(DlssRefusalKind.Offline, Texts.Text("DlssUpdateOffline")) }, null);
        }

        DlssUpdateOutcome decided = UpdateDecisions.Decide(asked, newest);
        return (decided, decided.Refusal is null ? game with { Replaced = [.. asked.Where(file => file.IsBehind(newest))], Newest = newest } : null);
    }

    // Step 2: the game's files read live, those of the families asked.
    private async Task<GameRuntime[]> AskedAsync(DlssUpdateRequest request, UpdateTarget game, CancellationToken cancellationToken)
    {
        GameRuntimeStates states = await RuntimeStateReader.ReadAsync(game.GameFolder, game.InstallFolder, game.Recorded, parts.Logger, cancellationToken);
        return [.. states.Files.Where(file => request.Families.Count == 0 || request.Families.Contains(file.Family))];
    }

    // Steps 5 to 9: NVIDIA's files gathered, the targets read again, the plan checked and run as one transaction.
    private async Task<DlssUpdateOutcome> ReplaceAsync(UpdateTarget target, DlssUpdateOutcome decided, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<RuntimeFamily, string> gathered, DlssRefusal? failed) = await GatherAsync(target, cancellationToken);
        if (failed is not null)
        {
            return decided with { Refusal = failed };
        }

        (InstallPlan plan, IReadOnlyList<string> dropped) = await UpdatePlans.PlanAsync(target, gathered, parts.ToolVersion, cancellationToken);
        DlssUpdateOutcome planned = decided with { Notes = dropped };
        return await new UpdateChecks(parts).CheckAsync(target.GameFolder, target.InstallFolder, plan, cancellationToken) is { } blocked
            ? planned with { Refusal = blocked }
            : await new UpdateTransaction(parts).RunAsync(target, plan, planned, progress, cancellationToken);
    }

    // Steps 6 and 7: NVIDIA's files in the cache, then each target read again.
    private async Task<(IReadOnlyDictionary<RuntimeFamily, string> Gathered, DlssRefusal? Failed)> GatherAsync(UpdateTarget target, CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<RuntimeFamily, string> gathered, DlssRefusal? failed) = await new UpdateFiles(runtimes, files).GatherAsync(target.Replaced.Select(file => file.Family), cancellationToken);
        return (gathered, failed ?? await UpdateFiles.ChangedAsync(target.Replaced, cancellationToken));
    }
}

/// <summary>The update's transaction (step 8): install's, a failure rolling the game back whole, and the report of what it replaced.</summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateTransaction(DlssJobParts parts)
{
    /// <summary>Runs <paramref name="plan"/>; <paramref name="planned"/> with what it replaced, or why it stopped.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the game was rolled back.</exception>
    public async Task<DlssUpdateOutcome> RunAsync(UpdateTarget target, InstallPlan plan, DlssUpdateOutcome planned, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        RefusedChange refused = new();
        return await parts.Transaction(refused).RunAsync(plan, progress, cancellationToken) switch
        {
            InstallCommitted committed => await CommittedAsync(target, planned, committed, cancellationToken),
            InstallFailed failure => planned with { Refusal = DlssJobParts.Failure(failure, refused, target.GameFolder, "DlssUpdateReplaceRefused") },
            InstallRefused refusedPlan => planned with { Refusal = DlssJobParts.Refused(refusedPlan) },
            var other => throw new InvalidOperationException($"an update does not end as {other}"),
        };
    }

    private async Task<DlssUpdateOutcome> CommittedAsync(UpdateTarget target, DlssUpdateOutcome planned, InstallCommitted committed, CancellationToken cancellationToken) => planned with
    {
        Replaced = await UpdateDecisions.ReplacedAsync(parts.Records, target, cancellationToken),
        Notes = [.. planned.Notes, .. committed.Notes, .. committed.Warnings],
    };
}

/// <summary>The update's decisions per file (step 4) and its report (step 9).</summary>
internal static class UpdateDecisions
{
    /// <summary>Each file replaced or skipped with its reason; none to replace is the answer, with every reason.</summary>
    public static DlssUpdateOutcome Decide(IReadOnlyList<GameRuntime> asked, RuntimeStamps newest)
    {
        List<SkippedRuntime> skipped = [];
        foreach (GameRuntime file in asked)
        {
            if (SkipReason(file, newest) is { } reason)
            {
                skipped.Add(new(file.Family, file.Path, reason));
            }
        }

        return new()
        {
            Newest = newest,
            Skipped = skipped,
            Refusal = skipped.Count == asked.Count ? new(DlssRefusalKind.Nothing, Texts.Text("DlssUpdateNothingLeft")) : null,
        };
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
        InstallRecord? after = (await records.FindAsync(target.InstallFolder, cancellationToken))?.Record;
        return [.. target.Replaced.Select(file => new ReplacedRuntime(file.Family, file.Path, file.Version, target.Newest.VersionOf(file.Family)!, BackedUp(target.Recorded?.Record, after, file.Path)))];
    }

    private static bool BackedUp(InstallRecord? before, InstallRecord? after, string path) =>
        OriginalAt(after, path) is { } now && OriginalAt(before, path)?.Matches(now) != true;

    private static FileFacts? OriginalAt(InstallRecord? record, string path) =>
        record?.Placed.FirstOrDefault(entry => entry.Layer == RecordLayer.DlssUpdate && string.Equals(RecordPaths.Key(entry.Path), RecordPaths.Key(path), StringComparison.OrdinalIgnoreCase))?.Original?.Facts;
}
