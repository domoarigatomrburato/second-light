using System.Collections.Frozen;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>Install's refusals and failures as a DLSS job's refusal, in the job's words: one translation per source.</summary>
public static class DlssRefusals
{
    /// <summary>The refusals a DLSS update may be asked to go past ("update anyway"): an anti-cheat and a game marked "keep its own".</summary>
    public static IReadOnlySet<DlssRefusalKind> Allowable { get; } = FrozenSet.Create(DlssRefusalKind.AntiCheat, DlssRefusalKind.Kept);

    /// <summary>
    /// A transaction that did not commit, as <paramref name="stopped"/> says: a rollback that stopped part way as its note says it,
    /// any other failure as its cause (<see cref="Of(NoteCause, string, JobWording)"/>), a refusal of its plan as
    /// <see cref="Of(InstallRefused, JobWording)"/> says it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The transaction ended otherwise: none of the DLSS jobs' ends.</exception>
    internal static DlssRefusal Of(InstallOutcome stopped, string gameFolder, JobWording words) => stopped switch
    {
        InstallFailed { Note.Outcome: FailureOutcome.RollbackIncomplete } failed => new(DlssRefusalKind.ReadOnly, failed.Note.OneLine),
        InstallFailed failed => Of(failed.Cause, gameFolder, words),
        InstallRefused refused => Of(refused, words),
        _ => throw new InvalidOperationException($"a DLSS job does not end as {stopped}"),
    };

    /// <summary>
    /// A failure that changed nothing, as <paramref name="cause"/> says: a full drive or a held file in install's own words; a
    /// change Windows refused in <paramref name="words"/>', naming the file below <paramref name="gameFolder"/>; anything else as
    /// install's cause says it, each followed by "Nothing was changed".
    /// </summary>
    internal static DlssRefusal Of(NoteCause cause, string gameFolder, JobWording words) => cause switch
    {
        { Kind: not (FailureKind.DiskFull or FailureKind.Locked), Detail: { Path: { } path, Reason: { } reason } } =>
            new(DlssRefusalKind.ReadOnly, Texts.Format(words.ReplaceRefusedId, RecordPaths.KeyBelow(gameFolder, path) ?? path, reason)),
        _ => new(KindOf(cause), cause.Text + " " + Texts.Text("DlssNothingChanged")),
    };

    /// <summary>
    /// A failure outside the transaction, as <paramref name="cause"/> says it and claiming nothing of what it left: the job may
    /// already have written (an open record recovered) before it failed.
    /// </summary>
    internal static DlssRefusal Failed(NoteCause cause) => new(KindOf(cause), cause.Text);

    private static DlssRefusalKind KindOf(NoteCause cause) => cause.Kind switch
    {
        FailureKind.DiskFull => DlssRefusalKind.Space,
        FailureKind.Locked => DlssRefusalKind.Held,
        _ => DlssRefusalKind.ReadOnly,
    };

    /// <summary>A program from <paramref name="game"/>'s folders that <paramref name="processes"/> lists, in <paramref name="words"/>'; null when none runs.</summary>
    internal static DlssRefusal? Running(GameEntry game, IProcesses processes, JobWording words) =>
        FolderRefusals.GameRunning(processes, game.FullFolder, game.RecordFolder) is { } running ? Of(running, words) : null;

    /// <summary>One of install's blockers: a program running in <paramref name="words"/>' naming it, any other in install's words.</summary>
    internal static DlssRefusal Of(InstallBlocker blocker, JobWording words) => blocker.Kind switch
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
    internal static DlssRefusal Of(InstallRefused refused, JobWording words) =>
        !words.TakesBack ? new(DlssRefusalKind.Record, refused.Text)
        : new(refused.Reason == InstallRefusal.BackupChanged ? DlssRefusalKind.BackupChanged : DlssRefusalKind.Record, TakeBackReport.Refused(refused).Text);

    /// <summary>
    /// Why the record past one an earlier run left open refuses the job: the game running in <paramref name="words"/>', a recovery
    /// that failed in install's, the record's own refusal as <see cref="Of(InstallRefused, JobWording)"/> says it; null when none.
    /// </summary>
    internal static DlssRefusal? Of(FinishedRecord finished, JobWording words) => finished switch
    {
        { Running: { } running } => Of(running, words),
        { Stopped: { } failed } => new(DlssRefusalKind.Record, failed.Note.OneLine),
        { Refused: { } refused } => Of(refused, words),
        _ => null,
    };
}
