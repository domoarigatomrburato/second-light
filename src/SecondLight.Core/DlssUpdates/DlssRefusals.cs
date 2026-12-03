using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The words of one DLSS job (the update, restore original), by text id: a program running, a change Windows refused, a
/// cancellation, and whether the job takes a layer back, whose record and changed backup refusals are said in the uninstall's words.
/// </summary>
/// <param name="RunningId">The refusal while a program from the game's folders runs, naming the program.</param>
/// <param name="ReplaceRefusedId">A change Windows refused, naming the file and Windows' reason.</param>
/// <param name="CancelledId">What the note of a cancellation says.</param>
/// <param name="TakesBack">Whether the job takes a layer back.</param>
internal sealed record JobWording(string RunningId, string ReplaceRefusedId, string CancelledId, bool TakesBack)
{
    /// <summary>The update's words, a cancellation in install's.</summary>
    public static JobWording Update { get; } = new("DlssUpdateRunning", "DlssUpdateReplaceRefused", "InstallCancelled", TakesBack: false);

    /// <summary>Restore original's words.</summary>
    public static JobWording Restore { get; } = new("DlssRestoreRunning", "DlssRestoreReplaceRefused", "DlssRestoreCancelled", TakesBack: true);

    /// <summary>What the note of a cancellation says.</summary>
    public string Cancelled => Texts.Text(CancelledId);
}

/// <summary>Install's refusals and failures as a DLSS job's refusal, in the job's words: one translation per source.</summary>
internal static class DlssRefusals
{
    /// <summary>
    /// A job that rolled back, as <paramref name="failed"/> says: a rollback that stopped part way as its note says it, anything
    /// else as its cause (<see cref="Of(NoteCause, string, JobWording)"/>).
    /// </summary>
    public static DlssRefusal Of(InstallFailed failed, string gameFolder, JobWording words) =>
        failed.Note.Outcome == FailureOutcome.RollbackIncomplete
            ? new(DlssRefusalKind.ReadOnly, failed.Note.OneLine)
            : Of(failed.Cause, gameFolder, words);

    /// <summary>A transaction that did not commit, as <paramref name="stopped"/> says: a failure or a refusal of its plan.</summary>
    /// <exception cref="InvalidOperationException">The transaction ended otherwise: none of the DLSS jobs' ends.</exception>
    public static DlssRefusal Of(InstallOutcome stopped, string gameFolder, JobWording words) => stopped switch
    {
        InstallFailed failed => Of(failed, gameFolder, words),
        InstallRefused refused => Of(refused, words),
        _ => throw new InvalidOperationException($"a DLSS job does not end as {stopped}"),
    };

    /// <summary>
    /// A failure outside the transaction, which changed nothing, as install's note would describe it, the drives of a full one
    /// named through <paramref name="space"/> (<see cref="Of(NoteCause, string, JobWording)"/>).
    /// </summary>
    public static DlssRefusal Of(Exception failure, string gameFolder, IFreeSpace space, JobWording words) =>
        Of(NoteCauses.Describe(failure, gameFolder, space), gameFolder, words);

    /// <summary>
    /// A failure that changed nothing, as <paramref name="cause"/> says: a full drive or a held file in install's own words; a
    /// change Windows refused in <paramref name="words"/>', naming the file below <paramref name="gameFolder"/>; anything else as
    /// install's cause says it, each followed by "Nothing was changed".
    /// </summary>
    public static DlssRefusal Of(NoteCause cause, string gameFolder, JobWording words)
    {
        string nothingChanged = cause.Text + " " + Texts.Text("DlssNothingChanged");
        return cause switch
        {
            { Kind: FailureKind.DiskFull } => new(DlssRefusalKind.Space, nothingChanged),
            { Kind: FailureKind.Locked } => new(DlssRefusalKind.Held, nothingChanged),
            { Detail: { Path: { } path, Reason: { } reason } } => new(DlssRefusalKind.ReadOnly, Texts.Format(words.ReplaceRefusedId, RecordPaths.KeyBelow(gameFolder, path) ?? path, reason)),
            _ => new(DlssRefusalKind.ReadOnly, nothingChanged),
        };
    }

    /// <summary>One of install's blockers: a program running in <paramref name="words"/>' naming it, any other in install's words.</summary>
    public static DlssRefusal Of(InstallBlocker blocker, JobWording words) => blocker.Kind switch
    {
        BlockerKind.GameRunning => new(DlssRefusalKind.Running, Texts.Format(words.RunningId, Path.GetFileName(blocker.Program))),
        BlockerKind.Record or BlockerKind.Plan => new(DlssRefusalKind.Record, blocker.Text),
        BlockerKind.Locked => new(DlssRefusalKind.Held, blocker.Text),
        BlockerKind.FreeSpace => new(DlssRefusalKind.Space, blocker.Text),
        _ => new(DlssRefusalKind.ReadOnly, blocker.Text),
    };

    /// <summary>
    /// A refusal of the record or the plan before anything was written: in install's words, or for a job that takes a layer back,
    /// the record's or a changed backup's in the uninstall's, as a layer's taking back says it.
    /// </summary>
    public static DlssRefusal Of(InstallRefused refused, JobWording words) =>
        !words.TakesBack ? new(DlssRefusalKind.Record, refused.Text)
        : new(refused.Reason == InstallRefusal.BackupChanged ? DlssRefusalKind.BackupChanged : DlssRefusalKind.Record, TakeBackReport.Refused(refused).Text);

    /// <summary>
    /// Why the record past one an earlier run left open refuses the job: the game running in <paramref name="words"/>', a recovery
    /// that failed in install's, the record's own refusal as <see cref="Of(InstallRefused, JobWording)"/> says it; null when none.
    /// </summary>
    public static DlssRefusal? Of(FinishedRecord finished, JobWording words) => finished switch
    {
        { Running: { } running } => Of(running, words),
        { Stopped: { } failed } => new(DlssRefusalKind.Record, failed.Note.OneLine),
        { Refused: { } refused } => Of(refused, words),
        _ => null,
    };
}
