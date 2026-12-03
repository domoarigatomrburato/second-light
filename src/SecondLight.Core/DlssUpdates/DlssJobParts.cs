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
    /// A job that rolled back, as <paramref name="note"/> says, in its words: a full drive or a held file in install's own; a change
    /// Windows refused in <paramref name="refusedTextId"/>'s, naming the file; anything else as install's note says it. "Nothing was
    /// changed" only when the rollback was whole.
    /// </summary>
    public static DlssRefusal Failure(FailureNote note, string gameFolder, string refusedTextId)
    {
        if (note.Outcome == FailureOutcome.RollbackIncomplete)
        {
            return new(DlssRefusalKind.ReadOnly, note.OneLine);
        }

        string nothingChanged = note.CauseParagraph + " " + Texts.Text("DlssNothingChanged");
        return note switch
        {
            { Kind: FailureKind.DiskFull } => new(DlssRefusalKind.Space, nothingChanged),
            { Kind: FailureKind.Locked } => new(DlssRefusalKind.Held, nothingChanged),
            { Cause: { Path: { } path, Reason: { } reason } } => new(DlssRefusalKind.ReadOnly, Texts.Format(refusedTextId, RecordPaths.KeyBelow(gameFolder, path) ?? path, reason)),
            _ => new(DlssRefusalKind.ReadOnly, nothingChanged),
        };
    }

    /// <summary>
    /// The record in <paramref name="installFolder"/>, one an earlier run left open finished first and read again; the refusal, in
    /// install's words, when it could not be finished, and in <paramref name="runningTextId"/>'s (when given) while a program
    /// from the game's folders runs.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> FinishedRecordAsync(string gameFolder, string installFolder, string? runningTextId, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await Records.FindAsync(installFolder, cancellationToken);
        if (recorded?.State is not (InstallState.Installing or InstallState.Removing))
        {
            return (recorded, null);
        }

        if (runningTextId is not null && Refusals.GameRunning(gameFolder, installFolder, runningTextId) is { } running)
        {
            return (recorded, new(DlssRefusalKind.Running, running.Text));
        }

        return await Transaction.RecoverAsync(gameFolder, installFolder, ToolVersion, cancellationToken) switch
        {
            InstallFailed failed => (recorded, new(DlssRefusalKind.Record, failed.Note.OneLine)),
            InstallRefused refused => (recorded, Refused(refused)),
            _ => (await Records.FindAsync(installFolder, cancellationToken), null),
        };
    }

    /// <summary>A refusal of the record or the plan before anything was written, in install's words.</summary>
    public static DlssRefusal Refused(InstallRefused refused) => new(DlssRefusalKind.Record, refused.Text);
}
