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
    /// <summary>The record the checks read, and the first check that refuses <paramref name="target"/>'s plan; null when it can run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> CheckAsync(UpdateTarget target, InstallPlan plan, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await parts.Records.FindAsync(target.InstallFolder, cancellationToken);
        InstallRefused? refused = InstallChecks.RefusalOf(plan, recorded, parts.Refusals.Shared);
        PlanChecked planned = new(target.Game, target.GameFolder, target.InstallFolder, plan, PriorInstall.Of(refused is null ? recorded : null, new(plan.GameFolder), parts.Logger), refused);
        return (recorded, await FirstAsync(planned, cancellationToken));
    }

    // The first of install's blockers of the plan, as the update's refusal.
    private async Task<DlssRefusal?> FirstAsync(PlanChecked planned, CancellationToken cancellationToken)
    {
        List<InstallBlocker> blockers = [];
        _ = await parts.Refusals.FolderAndPlanAsync(blockers, planned, "DlssUpdateRunning", cancellationToken);
        return blockers is [var first, ..] ? new(KindOf(first.Kind), first.Text) : null;
    }

    private static DlssRefusalKind KindOf(BlockerKind kind) => kind switch
    {
        BlockerKind.GameRunning => DlssRefusalKind.Running,
        BlockerKind.Record or BlockerKind.Plan => DlssRefusalKind.Record,
        BlockerKind.Locked => DlssRefusalKind.Held,
        BlockerKind.FreeSpace => DlssRefusalKind.Space,
        _ => DlssRefusalKind.ReadOnly,
    };
}
