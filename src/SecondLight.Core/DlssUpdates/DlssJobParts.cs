using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// What one DLSS job (the update, restore original) runs on: install's records, checks, transaction and taking back, built over
/// one set of the transaction's parts, and the person's settings.
/// </summary>
/// <param name="Parts">What install's transaction and taking back run on: the records, the running programs, the job's logger.</param>
/// <param name="Refusals">Install's refusal checks.</param>
/// <param name="ToolVersion">The build running, as the record names it.</param>
/// <param name="Settings">The person's settings: the games marked "keep its own".</param>
internal sealed record DlssJobParts(TransactionParts Parts, InstallRefusals Refusals, string ToolVersion, SettingsStore Settings)
{
    /// <summary>Reads the records.</summary>
    public InstallRecords Records => Parts.Records;

    /// <summary>The running programs, listed live at each guard.</summary>
    public IProcesses Processes => Parts.Processes;

    /// <summary>Where the job logs.</summary>
    public ILogger Logger => Parts.Logger;

    /// <summary>Install's transaction.</summary>
    public InstallTransaction Transaction => new(Parts);

    /// <summary>Install's taking back of a layer.</summary>
    public LayerTakeBack TakeBack => new(Parts);

    /// <summary>A job on <paramref name="gameFolder"/> that failed other than by a cancellation, in its cause's words (<see cref="DlssRefusals.Failed"/>).</summary>
    public DlssRefusal Failed(Exception failure, string gameFolder) =>
        DlssRefusals.Failed(NoteCauses.Describe(failure, gameFolder, Parts.Space));

    /// <summary>
    /// The record in <paramref name="installFolder"/> past one an earlier run left open (<see cref="InstallTransaction.FinishedRecordAsync"/>),
    /// and why it refuses the job, in <paramref name="words"/> (<see cref="DlssRefusals.Of(FinishedRecord, JobWording)"/>).
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public async Task<(FinishedRecord Finished, DlssRefusal? Refusal)> FinishedRecordAsync(string gameFolder, string installFolder, JobWording words, CancellationToken cancellationToken)
    {
        FinishedRecord finished = await Transaction.FinishedRecordAsync(gameFolder, installFolder, ToolVersion, await Records.FindAsync(installFolder, cancellationToken), cancellationToken);
        return (finished, DlssRefusals.Of(finished, words));
    }
}
