using System.Runtime.ExceptionServices;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// Uninstalls a game: from its install record when there is one (what the record names removed, what it replaced
/// put back, and nothing else), or by known file names when the record is missing, damaged or the wrong shape.
/// Its caller refuses it while the game runs (<see cref="LayerTakeBack"/>). Idempotent and resumable: what could not be removed stays on the record, and
/// the next uninstall finishes the job.
/// </summary>
/// <param name="parts">What it runs on.</param>
internal sealed class Uninstaller(TransactionParts parts)
{
    /// <summary>Where each line of the report is said as it is reached, so a cancelled uninstall has already said what it did; null for nowhere.</summary>
    public IProgress<string>? Lines { get; init; }

    private TransactionParts Parts => parts;

    // Built once, at first use.
    private TransactionDisks Disks => field ??= parts.Disks();

    /// <summary>
    /// Uninstalls what <paramref name="recorded"/>, the record of the full <paramref name="installFolder"/> as just read, names,
    /// past the refusals (<see cref="RecordRefusal"/>, and the game running), which the caller asked. A transaction an earlier run
    /// left open is finished first. The folder's failure note is cleared as it starts.
    /// </summary>
    /// <param name="gameFolder">The game folder: nothing outside it is touched.</param>
    /// <param name="installFolder">The folder holding the executable and the record.</param>
    /// <param name="toolVersion">The build running, for the failure note.</param>
    /// <param name="recorded">The folder's record, as just read.</param>
    /// <param name="cancellationToken">Stops between two paths of the record; what was not reached stays on it.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled: the record lists what is left.</exception>
    public Task<UninstallOutcome> RunAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        new Run(this, gameFolder, installFolder, toolVersion, recorded).RunAsync(cancellationToken);

    /// <summary>
    /// Why the record <paramref name="recorded"/> refuses its removal from <paramref name="gameFolder"/>: newer than this build, or
    /// unreadable now, it is never guessed at; nor is a record naming another game folder. A damaged record is no refusal: the
    /// uninstall falls back to known names. Null when none.
    /// </summary>
    internal static UninstallRefused? RecordRefusal(string gameFolder, RecordedInstall? recorded)
    {
        if (recorded is { Record: null, Problem: RecordProblem.Newer or RecordProblem.Inaccessible })
        {
            return new(UninstallRefusal.RecordUnreadable) { Problem = recorded.Problem };
        }

        return recorded?.Record is not null && InstallChecks.RecordRefusal(new(gameFolder), recorded) is not null
            ? new(UninstallRefusal.RecordOutsideGameFolder)
            : null;
    }

    /// <summary>One uninstall of one folder, past its refusals, on one disk.</summary>
    private sealed class Run(Uninstaller owner, string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded)
    {
        private readonly InstallDisk _disk = owner.Disks.Removal();
        private readonly Failures _failures = owner.Parts.Failures(FailureSubject.Of(gameFolder, installFolder, recorded, toolVersion));

        // The note cleared first; an error that stops the uninstall is kept as the note; nothing left drops the per-game state.
        public async Task<UninstallOutcome> RunAsync(CancellationToken cancellationToken)
        {
            _failures.ClearNote(cancellationToken);
            try
            {
                UninstallOutcome outcome = recorded?.Record is null
                    ? await new KnownNamesCleanup(_disk, owner.Parts.Logger, owner.Lines).RunAsync(recorded?.Problem, gameFolder, installFolder, cancellationToken)
                    : await FromRecordAsync(cancellationToken);
                if (outcome is UninstallFinished { Complete: true })
                {
                    // Nothing of the install is left: its verdicts, measurements, plans and note go with it.
                    _failures.DropState();
                }

                return outcome;
            }
            catch (Exception stopped) when (stopped is not OperationCanceledException)
            {
                return new UninstallFailed(_failures.UninstallStopped(stopped, _disk.Changed));
            }
        }

        // An open transaction goes first: a removal part way is this uninstall's own, a rollback's too, which it finishes as an
        // uninstall; after a rollback or a commit, the record as it then is goes.
        private async Task<UninstallOutcome> FromRecordAsync(CancellationToken cancellationToken)
        {
            RecordRemoval removal = owner.Disks.Removal(_disk, installFolder, forUninstall: true, owner.Lines);
            Recovery recovery = await RecoverAsync(removal, cancellationToken);
            if (recovery.Failed is { } failed)
            {
                return new UninstallFailed(failed.Note) { Recovered = true };
            }

            if (recovery.RemovalStopped is { } stopped)
            {
                ExceptionDispatchInfo.Throw(stopped);
            }

            if (recovery.Removal is { } removed)
            {
                return removed;
            }

            // An open install rolled back whole leaves nothing to remove.
            RecordedInstall? found = recovery.Ran ? await owner.Parts.Records.FindAsync(installFolder, cancellationToken) : recorded;
            UninstallFinished finished = found is { Record: { } record, GameFolder: { } recordGameFolder }
                ? await removal.RunAsync(record, recordGameFolder, installFolder, cancellationToken)
                : UninstallFinished.Nothing;
            return finished with { Recovered = recovery.Recovered };
        }

        // The game was found not running as the uninstall started.
        private Task<Recovery> RecoverAsync(RecordRemoval removal, CancellationToken cancellationToken) =>
            owner.Disks.Recovery(installFolder, _failures, _disk, removal, static () => false).RunAsync(recorded, cancellationToken);
    }
}
