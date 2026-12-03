using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>A transaction an earlier run left open in a folder, finished before a job reads the record.</summary>
/// <param name="parts">What it runs on.</param>
internal sealed class OpenRecords(TransactionParts parts)
{
    /// <summary>
    /// The record of the full <paramref name="installFolder"/>, <paramref name="recorded"/> as just read, past a transaction an
    /// earlier run left open (an install or a removal part way): the record's own refusals first (it cannot be read, or names a
    /// game folder outside <paramref name="gameFolder"/>), then, while no program from the game or install folder runs, the open
    /// transaction finished, as <see cref="InstallTransaction.RecoverAsync"/> does, and the record read again; a removal it leaves
    /// part way refuses any job over it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read again.</exception>
    public async Task<FinishedRecord> FinishedRecordAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        if (InstallChecks.RecordRefusal(new(gameFolder), recorded) is { } refused)
        {
            return new(recorded, Recovered: false) { Refused = refused };
        }

        bool open = recorded?.State is InstallState.Installing or InstallState.Removing;
        if (open)
        {
            // Never recovered beside the game.
            if (FolderRefusals.GameRunning(parts.Processes, gameFolder, installFolder) is { } running)
            {
                return new(recorded, Recovered: false) { Running = running };
            }

            if (await RecoverAsync(gameFolder, installFolder, toolVersion, recorded) is { } failed)
            {
                return new(recorded, Recovered: true) { Stopped = failed };
            }

            recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        }

        return new(recorded, open) { Refused = recorded?.State == InstallState.Removing ? new InstallRefused(InstallRefusal.RemovalUnfinished) : null };
    }

    /// <summary>Finishes what <paramref name="recorded"/>, past its refusals, left open; its failure, kept as the note, when it could not be.</summary>
    public async Task<InstallFailed?> RecoverAsync(string gameFolder, string installFolder, string toolVersion, RecordedInstall? recorded) =>
        (await Recovery(installFolder, parts.Failures(FailureSubject.Of(gameFolder, installFolder, recorded, toolVersion))).RunAsync(recorded, CancellationToken.None)).Failed is { } failed
            ? failed with { Recovered = true }
            : null;

    // A removal part way is finished only while no program from the game or install folder runs.
    private TransactionRecovery Recovery(string installFolder, Failures failures) =>
        parts.Disks().Recovery(installFolder, failures, removal: false, () => RunningGames.Of(parts.Processes, failures.Subject.GameFolder, installFolder) is not null);
}

/// <summary>A folder's record past a transaction an earlier run left open, or why it stopped.</summary>
/// <param name="Recorded">The record as it now is: read again after the recovery, as read when none was open.</param>
/// <param name="Recovered">Whether a transaction left open was finished, or tried, first.</param>
internal sealed record FinishedRecord(RecordedInstall? Recorded, bool Recovered)
{
    /// <summary>The program running from the game or install folder, which left the open transaction as it is; null otherwise.</summary>
    public InstallBlocker? Running { get; init; }

    /// <summary>The failure of the open transaction's recovery, kept as the folder's note; null when it was finished, or none was open.</summary>
    public InstallFailed? Stopped { get; init; }

    /// <summary>Why the record refuses any job over it: unreadable, elsewhere (both before any recovery), a removal left part way; null when none.</summary>
    public InstallRefused? Refused { get; init; }
}
