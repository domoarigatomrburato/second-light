using Microsoft.Extensions.Logging;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Games;

/// <summary>
/// The jobs that work from a folder's record alone, with no component to fetch (the uninstall, the recovery), and the install's
/// pieces that share their places: the checks and the transaction.
/// </summary>
/// <param name="host">The process's seams.</param>
/// <param name="records">Reads and saves the records.</param>
/// <param name="store">The per-game state: the failure notes.</param>
/// <param name="places">The registry and the layer folder, the same as the install's checks.</param>
internal sealed class FolderJobs(ServiceHost host, InstallRecords records, GameStateStore store, SharedPlaces places)
{
    // What the transaction, the uninstall and a layer's taking back run on, each job's logger named where the job is built.
    private readonly TransactionParts _parts =
        new(records, store, host.Space, host.Processes, host.Time, host.Loggers.CreateLogger<InstallTransaction>(), NoWriteSteps.Instance, DiskSeam.Real) { Shared = places };

    /// <summary>
    /// The DLSS 5 uninstall of <paramref name="game"/>, from the record in its install folder, each line said to
    /// <paramref name="lines"/> as it is reached: the DLSS 5 install's layer taken back, the DLSS update's entries kept; the
    /// uninstall from the record when there are none.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the record lists what is left.</exception>
    public Task<UninstallOutcome> UninstallAsync(GameEntry game, IProgress<string>? lines, CancellationToken cancellationToken) =>
        new LayerTakeBack(_parts.For(host.Loggers.CreateLogger<LayerTakeBack>())) { Lines = lines }
            .RemoveDlss5Async(Path.GetFullPath(game.Folder), game.RecordFolder, host.ToolVersion, cancellationToken);

    /// <summary>The recovery of a transaction an earlier run left open in <paramref name="game"/>'s install folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public Task<InstallOutcome?> RecoverAsync(GameEntry game, CancellationToken cancellationToken) =>
        Transaction().RecoverAsync(Path.GetFullPath(game.Folder), game.RecordFolder, host.ToolVersion, cancellationToken);

    /// <summary>
    /// The DLSS update's and restore's pieces, over the same records, state and shared places, and the person's settings, the job
    /// logging as <typeparamref name="TJob"/>.
    /// </summary>
    public DlssJobParts Dlss<TJob>()
    {
        ILogger logger = host.Loggers.CreateLogger<TJob>();
        TransactionParts parts = _parts.For(logger);
        return new(records, Refusals(), new(parts), new(parts), logger, host.ToolVersion, host.Processes, host.Settings);
    }

    /// <summary>The install's checks against the machine, over the same shared places.</summary>
    public InstallRefusals Refusals() =>
        new(host.Access, host.Processes, host.Space, host.Loggers.CreateLogger<InstallRefusals>()) { Shared = places };

    /// <summary>A transaction over the service's records, state and shared places.</summary>
    public InstallTransaction Transaction() => new(_parts);
}
