using SecondLight.Core.Install;
using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>
/// Builds the install's engines a job runs, each ready, over the process-wide pieces (handoff, "For M7"): the route install, the
/// uninstall, the recovery and the layer files' clean-up, and the version check. Each engine logs as itself.
/// </summary>
/// <param name="pieces">The process-wide pieces.</param>
internal sealed class InstallEngines(JobPieces pieces)
{
    /// <summary>The route install and its preview, under the job's token.</summary>
    public GameInstaller Installer(CancellationToken cancellationToken) =>
        new(pieces.Host, pieces.Records, new RouteInstaller(new RoutePhases(pieces.Records, pieces.Refusals(), Transaction(), pieces.Sources.Gather(cancellationToken), pieces.Sources.Cache, pieces.Host.SystemFolder)));

    /// <summary>
    /// The DLSS 5 uninstall of <paramref name="game"/>, from the record in its install folder, each line said to
    /// <paramref name="lines"/> as it is reached.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the transaction was rolled back, or the record lists what is left.</exception>
    public Task<UninstallOutcome> UninstallAsync(GameEntry game, IProgress<string>? lines, CancellationToken cancellationToken) =>
        new LayerTakeBack(pieces.PartsFor<LayerTakeBack>()) { Lines = lines }.RemoveDlss5Async(game.FullFolder, game.RecordFolder, pieces.Host.ToolVersion, cancellationToken);

    /// <summary>The uninstall of <paramref name="game"/> cancelled by <paramref name="cancelled"/>, with what its record still lists (<see cref="UninstallLeft"/>).</summary>
    public Task<UninstallCancelledException> CancelledAsync(GameEntry game, OperationCanceledException cancelled) =>
        UninstallLeft.CancelledAsync(pieces.Records, game, cancelled);

    /// <summary>The recovery of a transaction an earlier run left open in <paramref name="game"/>'s install folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public Task<InstallOutcome?> RecoverAsync(GameEntry game, CancellationToken cancellationToken) =>
        Transaction().RecoverAsync(game.FullFolder, game.RecordFolder, pieces.Host.ToolVersion, cancellationToken);

    /// <summary>The transaction: the layer files' clean-up, and the route install's.</summary>
    public InstallTransaction Transaction() => new(pieces.Parts);

    /// <summary>"Check versions", in a new run under the job's token.</summary>
    public VersionCheck VersionCheck(CancellationToken cancellationToken) =>
        new(pieces.Records, pieces.Sources.Run(cancellationToken), pieces.Logger<VersionCheck>());
}
