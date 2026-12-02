using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.Games;

/// <summary>
/// The engine's parts a job runs on (handoff, "For M7"), built per job over the process-wide pieces: the sources, the records,
/// the per-game state and the shared places, the same for the checks, the transaction and the uninstall.
/// </summary>
internal sealed class JobParts : IDisposable
{
    private readonly ServiceHost _host;
    private readonly JobSources _sources;
    private readonly FolderJobs _folders;
    private readonly InstallRequests _requests;

    /// <param name="host">The process's seams.</param>
    /// <param name="net">The network's limits.</param>
    /// <param name="store">The per-game state, the one the service reads with.</param>
    public JobParts(ServiceHost host, NetOptions net, GameStateStore store)
    {
        _host = host;
        Records = new(host.Loggers.CreateLogger<InstallRecords>(), host.Time);
        _sources = new(host, net);
        _requests = new(host, Records, store);
        _folders = new(host, Records, store, new SharedPlaces(host.User, host.Machine, SharedPlaces.LayerFolderOf(host.Folders)));
    }

    /// <summary>Reads and saves the folders' records.</summary>
    public InstallRecords Records { get; }

    /// <summary>The preview of <paramref name="install"/>, whose view has facts and an offer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<RoutePreview> PreviewAsync(GameInstall install, CancellationToken cancellationToken) =>
        await Installer(cancellationToken).PreviewAsync(await _requests.ForAsync(install, cancellationToken), cancellationToken);

    /// <summary>The install of <paramref name="install"/>, whose view has facts and an offer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<RouteInstallOutcome> InstallAsync(GameInstall install, IProgress<DownloadProgress>? downloads, IProgress<InstallProgress>? progress, CancellationToken cancellationToken) =>
        await Installer(cancellationToken).InstallAsync(await _requests.ForAsync(install, cancellationToken), downloads, progress, cancellationToken);

    /// <summary>The uninstall of <paramref name="game"/>, from the record in its install folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled: the record lists what is left.</exception>
    public Task<UninstallOutcome> UninstallAsync(GameEntry game, IProgress<string>? lines, CancellationToken cancellationToken) => _folders.UninstallAsync(game, lines, cancellationToken);

    /// <summary>The recovery of a transaction an earlier run left open in <paramref name="game"/>'s install folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    public Task<InstallOutcome?> RecoverAsync(GameEntry game, CancellationToken cancellationToken) => _folders.RecoverAsync(game, cancellationToken);

    /// <summary>The DLSS update's and restore's jobs, over the same sources, records and places.</summary>
    public DlssJobs Dlss() => new(_host, _sources, _folders, Records);

    /// <summary>The layer files' clean-up.</summary>
    public Task CleanUpLayerFilesAsync() => _folders.Transaction().CleanUpLayerFilesAsync();

    /// <summary>"Check versions" over the games of <paramref name="games"/> that have facts, in a new run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<IReadOnlyList<GameVersions>> CheckVersionsAsync(IReadOnlyList<GameView> games, CancellationToken cancellationToken) =>
        _sources.CheckVersionsAsync(Records, games, cancellationToken);

    public void Dispose() => _sources.Dispose();

    // The install's phases for one job, under its token.
    private RouteInstaller Installer(CancellationToken cancellationToken) => new(new RoutePhases(
        Records,
        _folders.Refusals(),
        _folders.Transaction(),
        _sources.Gather(cancellationToken),
        _sources.Cache,
        _host.SystemFolder));
}
