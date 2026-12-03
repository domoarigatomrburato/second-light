using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>What the DLSS update and restore original run on: install's records, checks, transaction and taking back, over the process's seams.</summary>
/// <param name="Records">Reads the records.</param>
/// <param name="Refusals">Install's refusal checks.</param>
/// <param name="Transaction">Install's transaction.</param>
/// <param name="TakeBack">Install's taking back of a layer.</param>
/// <param name="Logger">Where the jobs log.</param>
/// <param name="ToolVersion">The build running, as the record names it.</param>
/// <param name="Processes">The running programs, listed live at each guard.</param>
/// <param name="Settings">The person's settings: the games marked "keep its own".</param>
internal sealed record DlssJobParts(InstallRecords Records, InstallRefusals Refusals, InstallTransaction Transaction, LayerTakeBack TakeBack, ILogger Logger, string ToolVersion, IProcesses Processes, SettingsStore Settings)
{
    /// <summary>
    /// A job that rolled back, as <paramref name="failed"/> says, in its words: a full drive or a held file in install's own; a
    /// change Windows refused in <paramref name="refusedTextId"/>'s, naming the file; anything else as install's cause says it.
    /// "Nothing was changed" only when the rollback was whole.
    /// </summary>
    public static DlssRefusal Failure(InstallFailed failed, string gameFolder, string refusedTextId)
    {
        FailureNote note = failed.Note;
        if (note.Outcome == FailureOutcome.RollbackIncomplete)
        {
            return new(DlssRefusalKind.ReadOnly, note.OneLine);
        }

        string nothingChanged = failed.Cause.Text + " " + Texts.Text("DlssNothingChanged");
        return note switch
        {
            { Kind: FailureKind.DiskFull } => new(DlssRefusalKind.Space, nothingChanged),
            { Kind: FailureKind.Locked } => new(DlssRefusalKind.Held, nothingChanged),
            { Cause: { Path: { } path, Reason: { } reason } } => new(DlssRefusalKind.ReadOnly, Texts.Format(refusedTextId, RecordPaths.KeyBelow(gameFolder, path) ?? path, reason)),
            _ => new(DlssRefusalKind.ReadOnly, nothingChanged),
        };
    }

    /// <summary>
    /// The record in <paramref name="installFolder"/> past one an earlier run left open (<see cref="InstallTransaction.FinishedRecordAsync"/>),
    /// and why it refuses the job: the game running in <paramref name="runningTextId"/>'s words, a recovery that failed in
    /// install's, the record's own refusal as <paramref name="said"/> words it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public async Task<(FinishedRecord Finished, DlssRefusal? Refusal)> FinishedRecordAsync(string gameFolder, string installFolder, string runningTextId, Func<InstallRefused, DlssRefusal> said, CancellationToken cancellationToken)
    {
        FinishedRecord finished = await Transaction.FinishedRecordAsync(gameFolder, installFolder, ToolVersion, await Records.FindAsync(installFolder, cancellationToken), cancellationToken);
        return (finished, finished switch
        {
            { Running: { } running } => Running(running, runningTextId),
            { Stopped: { } failed } => new(DlssRefusalKind.Record, failed.Note.OneLine),
            { Refused: { } refused } => said(refused),
            _ => null,
        });
    }

    /// <summary>A refusal of the record or the plan before anything was written, in install's words.</summary>
    public static DlssRefusal Refused(InstallRefused refused) => new(DlssRefusalKind.Record, refused.Text);

    /// <summary>The game running, as <paramref name="running"/> found it, in <paramref name="textId"/>'s words naming the program.</summary>
    public static DlssRefusal Running(InstallBlocker running, string textId) =>
        new(DlssRefusalKind.Running, Texts.Format(textId, Path.GetFileName(running.Program)));
}
