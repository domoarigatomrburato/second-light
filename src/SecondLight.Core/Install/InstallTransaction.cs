using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// Runs an install plan as one transaction: the record saved before the first change and before each group,
/// every change named on it first; the previous install's files held until commit; a check that what was
/// written is still there; and on any failure, cancellation included, a rollback to the folder as it was,
/// with the reason kept as the folder's failure note. A transaction an earlier run left open is finished first.
/// </summary>
/// <param name="parts">What it runs on.</param>
internal sealed class InstallTransaction(TransactionParts parts)
{
    // Built once, at first use.
    private TransactionDisks Disks => field ??= parts.Disks();

    /// <summary>
    /// Installs <paramref name="plan"/>. Refused, writing nothing, when the folder's record cannot be read, belongs
    /// elsewhere, or (installed, or open over such an install) was set up with a route or settings this version no longer knows, or the plan reaches
    /// outside the game folder or names a path twice. Otherwise the folder's failure note is cleared, an open transaction
    /// an earlier run left is finished, and the plan runs; a removal left part way that cannot be finished now refuses it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the install was rolled back and its note says so.</exception>
    /// <exception cref="ArgumentException">A step of the plan is still a pattern or a pending file: only the preview reads such a plan.</exception>
    public async Task<InstallOutcome> RunAsync(InstallPlan plan, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return await RunAsync(plan, await parts.Records.FindAsync(Path.GetFullPath(plan.InstallFolder), cancellationToken), resolved: null, progress, cancellationToken);
    }

    /// <summary>
    /// Installs <paramref name="plan"/> over <paramref name="recorded"/>, its folder's record as just read, as
    /// <see cref="RunAsync(InstallPlan, IProgress{InstallProgress}?, CancellationToken)"/> does, applying <paramref name="resolved"/>,
    /// the plan as the checks just made it concrete over that record (null: made concrete here). An open transaction finished
    /// first changes the folder: the plan is made concrete again over the record as it then is.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the install was rolled back and its note says so.</exception>
    /// <exception cref="ArgumentException">A step of the plan is still a pattern or a pending file: only the preview reads such a plan.</exception>
    internal async Task<InstallOutcome> RunAsync(InstallPlan plan, RecordedInstall? recorded, ResolvedInstall? resolved, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        if (plan.NeedsGathering)
        {
            throw new ArgumentException("a plan with patterns or pending files is the preview's: gather the real files first", nameof(plan));
        }

        string installFolder = Path.GetFullPath(plan.InstallFolder);
        // A plan the checks made concrete over this record passed its refusals there.
        return resolved is null && Refusal(plan, recorded) is { } refused
            ? refused
            : await RunCheckedAsync(new(plan, recorded, resolved), installFolder, progress, cancellationToken);
    }

    // Past the refusals: the note cleared, an open transaction finished (and the folder's record read and
    // checked again after it), then the plan.
    private async Task<InstallOutcome> RunCheckedAsync(Checked run, string installFolder, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        InstallPlan plan = run.Plan;
        Failures failures = parts.Failures(new(plan.GameFolder, installFolder, plan.Header.Replay?.Route, plan.Header.ToolVersion));
        failures.ClearNote(cancellationToken);
        Recovery recovery = await Recovery(installFolder, failures, removal: true).RunAsync(run.Recorded, CancellationToken.None);
        Checked now = recovery.Ran ? new(plan, await parts.Records.FindAsync(installFolder, cancellationToken), null) : run;
        InstallOutcome outcome = await AfterRecoveryAsync(now, recovery, failures, progress, cancellationToken);
        return outcome with { Recovered = recovery.Recovered };
    }

    // The failure when the open transaction could not be finished; else the plan, over the record as it now is.
    private async Task<InstallOutcome> AfterRecoveryAsync(Checked run, Recovery recovery, Failures failures, IProgress<InstallProgress>? progress, CancellationToken cancellationToken) =>
        recovery.Blocking
            ?? (recovery.Ran ? Refusal(run.Plan, run.Recorded) : null)
            ?? await Disks.Run(failures).RunAsync(run.Plan, run.Recorded, run.Resolved, progress, cancellationToken);

    private InstallRefused? Refusal(InstallPlan plan, RecordedInstall? recorded) =>
        InstallChecks.Logged(InstallChecks.RefusalOf(plan, recorded, parts.Shared), plan, recorded, parts.Logger);

    /// <summary>
    /// Finishes, and does nothing else, a transaction an earlier run left open in <paramref name="installFolder"/>
    /// (as the tool does at start for the folders it knows). A removal part way is finished as an uninstall
    /// would, a held file tried only for a moment; while the game runs, or with something left, its record stays
    /// for the next uninstall, and the per-game state, the failure note with it, stays too.
    /// Null when the folder holds none, it was finished, or it was a removal;
    /// a refusal when its record cannot be read or lies outside <paramref name="gameFolder"/>; the failure when
    /// it cannot be finished, kept as the folder's note.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public async Task<InstallOutcome?> RecoverAsync(string gameFolder, string installFolder, string toolVersion, CancellationToken cancellationToken)
    {
        installFolder = Path.GetFullPath(installFolder);
        RecordedInstall? recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        return InstallChecks.RecordRefusal(new(gameFolder), recorded) is { } refused
            ? refused
            : await new OpenRecords(parts).RecoverAsync(gameFolder, installFolder, toolVersion, recorded);
    }

    /// <summary>The record of the full <paramref name="installFolder"/> past a transaction an earlier run left open (<see cref="OpenRecords.FinishedRecordAsync"/>).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read again.</exception>
    internal Task<FinishedRecord> FinishedRecordAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        new OpenRecords(parts).FinishedRecordAsync(gameFolder, installFolder, toolVersion, recorded, cancellationToken);

    /// <summary>
    /// Deletes the layer folder's files no registration needs any more, which an uninstall left because a running Vulkan or
    /// OpenXR program held them: what the app calls at start. Nothing without a layer folder.
    /// </summary>
    internal Task CleanUpLayerFilesAsync() => Disks.CleanUpLayerFilesAsync();

    // A removal part way is finished only while no program from the game or install folder runs.
    private TransactionRecovery Recovery(string installFolder, Failures failures, bool removal) =>
        Disks.Recovery(installFolder, failures, removal, () => RunningGames.Of(parts.Processes, failures.Subject.GameFolder, installFolder) is not null);

    // A plan past its refusals, over the record as read, and the plan made concrete over it when the checks did.
    private sealed record Checked(InstallPlan Plan, RecordedInstall? Recorded, ResolvedInstall? Resolved);
}
