using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// Uninstalls a game: from its install record when there is one (what the record names removed, what it replaced
/// put back, and nothing else), or by known file names when the record is missing, damaged or the wrong shape.
/// Refused while the game runs. Idempotent and resumable: what could not be removed stays on the record, and
/// the next uninstall finishes the job.
/// </summary>
public sealed class Uninstaller
{
    private readonly InstallRecords _records;
    private readonly GameStateStore _store;
    private readonly IFreeSpace _space;
    private readonly IProcesses _processes;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly IWriteSteps _steps;
    private readonly DiskSeam _seam;

    /// <param name="records">Reads and saves the record.</param>
    /// <param name="store">The per-game state: the failure note, dropped with the rest once nothing is left.</param>
    /// <param name="space">Names the drives of a full-drive failure.</param>
    /// <param name="processes">The running programs, to refuse while the game runs.</param>
    /// <param name="time">The clock of the note and of the retries.</param>
    /// <param name="logger">Where the uninstall's lines go.</param>
    public Uninstaller(InstallRecords records, GameStateStore store, IFreeSpace space, IProcesses processes, TimeProvider time, ILogger<Uninstaller> logger)
        : this(records, store, space, processes, time, logger, NoWriteSteps.Instance, DiskSeam.Real)
    {
    }

    /// <summary>The uninstall with every change told to <paramref name="steps"/> first and made through <paramref name="seam"/>: the tests' crash and lock points.</summary>
    internal Uninstaller(InstallRecords records, GameStateStore store, IFreeSpace space, IProcesses processes, TimeProvider time, ILogger logger, IWriteSteps steps, DiskSeam seam)
    {
        _records = records;
        _store = store;
        _space = space;
        _processes = processes;
        _time = time;
        _logger = logger;
        _steps = steps;
        _seam = seam;
    }

    /// <summary>
    /// The registry and the layer folder whose registrations and graphics preferences the uninstall undoes; null when there are
    /// none, and those stay on the record.
    /// </summary>
    internal SharedPlaces? Shared { get; init; }

    /// <summary>Where each line of the report is said as it is reached, so a cancelled uninstall has already said what it did; null for nowhere.</summary>
    internal IProgress<string>? Lines { get; init; }

    // Built once, at first use: after Shared is set.
    private TransactionDisks Disks => field ??= new(_records, _steps, _time, _seam, _store, _logger, Shared);

    /// <summary>
    /// Uninstalls what was installed in <paramref name="installFolder"/>. Refused, changing nothing, while a program
    /// from the install or game folder runs, when the record is newer than this build or cannot be read right now,
    /// and when it names a game folder outside <paramref name="gameFolder"/>. A transaction an earlier run left open
    /// is finished first. The folder's failure note is cleared as it starts.
    /// </summary>
    /// <param name="gameFolder">The game folder: nothing outside it is touched.</param>
    /// <param name="installFolder">The folder holding the executable and the record.</param>
    /// <param name="toolVersion">The build running, for the failure note.</param>
    /// <param name="cancellationToken">Stops between two paths of the record; what was not reached stays on it.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled: the record lists what is left.</exception>
    public async Task<UninstallOutcome> RunAsync(string gameFolder, string installFolder, string toolVersion, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(installFolder);
        installFolder = Path.GetFullPath(installFolder);
        return await RunAsync(gameFolder, installFolder, toolVersion, await _records.FindAsync(installFolder, cancellationToken), cancellationToken);
    }

    /// <summary>Uninstalls what <paramref name="recorded"/>, the record of the full <paramref name="installFolder"/> as just read, names, as <see cref="RunAsync(string, string, string, CancellationToken)"/> does.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the record lists what is left.</exception>
    internal async Task<UninstallOutcome> RunAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken) =>
        (RecordRefusal(gameFolder, recorded) ?? (RunningGames.Of(_processes, gameFolder, installFolder) is not null ? new UninstallRefused(UninstallRefusal.GameRunning) : null)) is { } refused
            ? refused
            : await new Run(this, gameFolder, installFolder, toolVersion, recorded).RunAsync(cancellationToken);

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
        private readonly Failures _failures = new(owner._store, owner._space, owner._time, owner._logger, FailureSubject.Of(gameFolder, installFolder, recorded, toolVersion));

        // The note cleared first; an error that stops the uninstall is kept as the note; nothing left drops the per-game state.
        public async Task<UninstallOutcome> RunAsync(CancellationToken cancellationToken)
        {
            _failures.ClearNote(cancellationToken);
            try
            {
                UninstallOutcome outcome = recorded?.Record is null
                    ? await new KnownNamesCleanup(_disk, owner._logger, owner.Lines).RunAsync(recorded?.Problem, gameFolder, installFolder, cancellationToken)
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
            RecordedInstall? found = recovery.Ran ? await owner._records.FindAsync(installFolder, cancellationToken) : recorded;
            UninstallFinished finished = found is { Record: { } record, GameFolder: { } recordGameFolder }
                ? await removal.RunAsync(record, recordGameFolder, installFolder, cancellationToken)
                : new(0, [], 0);
            return finished with { Recovered = recovery.Recovered };
        }

        // The game was found not running as the uninstall started.
        private Task<Recovery> RecoverAsync(RecordRemoval removal, CancellationToken cancellationToken) =>
            owner.Disks.Recovery(installFolder, _failures, _disk, removal, static () => false).RunAsync(recorded, cancellationToken);
    }
}
