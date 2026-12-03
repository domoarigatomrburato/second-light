using SecondLight.Core.Install;
using SecondLight.Core.Records;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The checks just before the update's transaction, install's own over the plan as it will run (install.md, "Refusal checks"): the
/// folder writable and nothing started from the game meanwhile, the plan fits the record, no file it changes is held, and the drive
/// has the room for the new files beside the backups. Writes nothing.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateChecks(DlssJobParts parts)
{
    /// <summary>
    /// The record the checks read, the plan as they made it concrete over it (which the transaction applies), and the first check
    /// that refuses <paramref name="target"/>'s plan; null when it can run.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<CheckedUpdate> CheckAsync(UpdateTarget target, InstallPlan plan, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await parts.Records.FindAsync(target.InstallFolder, cancellationToken);
        InstallRefused? refused = InstallChecks.RefusalOf(plan, recorded, parts.Refusals.Shared);
        PlanChecked planned = new(target.Game, target.GameFolder, target.InstallFolder, plan, PriorInstall.Of(refused is null ? recorded : null, new(plan.GameFolder), parts.Logger), refused);
        return await FirstAsync(recorded, planned, cancellationToken);
    }

    // Install's checks of the plan over recorded, and the first blocker as the update's refusal.
    private async Task<CheckedUpdate> FirstAsync(RecordedInstall? recorded, PlanChecked planned, CancellationToken cancellationToken)
    {
        List<InstallBlocker> blockers = [];
        ResolvedInstall? resolved = await parts.Refusals.FolderAndPlanAsync(blockers, planned, cancellationToken);
        return new(recorded, resolved, blockers is [var first, ..] ? Refusal(first) : null);
    }

    // The first of install's blockers of the plan, as the update's refusal: a program running in the update's words.
    private static DlssRefusal Refusal(InstallBlocker first) =>
        first.Kind == BlockerKind.GameRunning ? DlssJobParts.Running(first, "DlssUpdateRunning") : new(KindOf(first.Kind), first.Text);

    private static DlssRefusalKind KindOf(BlockerKind kind) => kind switch
    {
        BlockerKind.Record or BlockerKind.Plan => DlssRefusalKind.Record,
        BlockerKind.Locked => DlssRefusalKind.Held,
        BlockerKind.FreeSpace => DlssRefusalKind.Space,
        _ => DlssRefusalKind.ReadOnly,
    };
}

/// <summary>What the update's last checks found.</summary>
/// <param name="Recorded">The record they read.</param>
/// <param name="Resolved">The plan made concrete over it; null when the record refused it or a file could not be read.</param>
/// <param name="Refusal">The first check that refuses the plan; null when it can run.</param>
internal sealed record CheckedUpdate(RecordedInstall? Recorded, ResolvedInstall? Resolved, DlssRefusal? Refusal);
