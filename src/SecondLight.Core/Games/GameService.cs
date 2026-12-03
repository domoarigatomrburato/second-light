using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Games;

/// <summary>
/// One game, one call: the one way the command line and the app read a game and act on it. Reading writes nothing, takes no
/// lock and asks nothing of the network; installing, uninstalling and recovering each hold the job lock for their whole run;
/// the preview and the version check write nothing and run beside a job. The engine's parts are built per job over one set of
/// shared places (the registry and the layer folder) for the checks, the transaction and the uninstall alike; the service
/// decides no route, plan or refusal of its own. One per process: it owns the network client.
/// </summary>
public sealed class GameService : IDisposable
{
    private readonly JobPieces _pieces;
    private readonly InstallEngines _engines;
    private readonly GameReads _reads;
    private readonly LockedRuns _runs;

    /// <summary>The service over <paramref name="host"/>'s seams, holding the job lock every process of the tool shares.</summary>
    public GameService(ServiceHost host)
        : this(host, new NetOptions(host?.ToolVersion ?? ""), JobLock.Name, NamedMutex.Open)
    {
    }

    /// <summary>
    /// The service with the network's limits, the job lock's name and how it is opened given: the tests' single attempt, a lock
    /// of their own, and an open that refuses.
    /// </summary>
    internal GameService(ServiceHost host, NetOptions net, string lockName, Func<string, Mutex> openLock)
    {
        ArgumentNullException.ThrowIfNull(host);
        _pieces = new(host, net);
        _engines = new(_pieces);
        _reads = new(_pieces);
        _runs = new(lockName, host.DataFolder, openLock);
        Dlss = new(new(_pieces), _runs);
    }

    /// <summary>Told once when a job finds the job lock held, before it waits: what the holder, in this process or another, is doing.</summary>
    public IProgress<JobWaiting>? Waiting
    {
        get => _runs.Waiting;
        init => _runs.Waiting = value;
    }

    /// <summary>
    /// The game in <paramref name="folder"/>, read as a folder the person added by hand: its executable ranked, then the view.
    /// A folder holding no executable gives a view whose entry says so.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameView> ReadFolderAsync(string folder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        return Task.Run(() => _reads.FolderAsync(folder, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// The entry of the game in <paramref name="folder"/>, read as <see cref="ReadFolderAsync"/> reads it, and nothing more: no
    /// record, card, route walk nor offer. What a job that works from the record alone needs.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameEntry> ReadFolderEntryAsync(string folder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        return Task.Run(() => _reads.FolderEntryAsync(folder, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// The view of <paramref name="game"/>, an entry the library holds, its executable as the library found it: the folder's
    /// record read now, what the game ships read with it, the facts and the offer.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameView> ReadAsync(GameEntry game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Task.Run(() => _reads.EntryAsync(game, cancellationToken), cancellationToken);
    }

    /// <summary>"What will happen?" for <paramref name="install"/>: phase 1 over the folder as it is now. Writes nothing, asks nothing, takes no lock.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<RoutePreview> PreviewAsync(GameInstall install, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(install);
        return GameInstaller.UnreadyPreview(install) is { } refused
            ? Task.FromResult(refused)
            : Task.Run(() => _engines.Installer(cancellationToken).PreviewAsync(install, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Installs <paramref name="install"/> as one job, under the job lock: phase 1, the gather, the check after it and the
    /// transaction, each only when the one before says yes. A game with no executable is refused with the library's verdict.
    /// </summary>
    /// <param name="install">The game, the route and the settings.</param>
    /// <param name="downloads">Where the gather reports its downloads.</param>
    /// <param name="progress">Where the transaction reports its steps.</param>
    /// <param name="cancellationToken">Stops the wait for the lock, or the install: during the transaction, rolled back.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<RouteInstallOutcome> InstallAsync(GameInstall install, IProgress<DownloadProgress>? downloads, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(install);
        if (GameInstaller.Unready(install) is { } refused)
        {
            return Task.FromResult(refused);
        }

        return _runs.RunAsync(
            LockedRuns.Jobs.Install,
            install.Game.Entry,
            () => _engines.Installer(cancellationToken).InstallAsync(install, downloads, progress, cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Uninstalls <paramref name="game"/> under the job lock, from the record in its install folder alone (by known names when
    /// the record is missing or damaged): its executable need not be there any more.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <param name="lines">Told each line of the report (<c>removed: ...</c>) as the uninstall reaches it, so a cancelled one has already said what it did; null for none.</param>
    /// <param name="cancellationToken">Stops between two paths of the record.</param>
    /// <exception cref="UninstallCancelledException">The token was cancelled: what the record still lists is said.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<UninstallOutcome> UninstallAsync(GameEntry game, IProgress<string>? lines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        // Started whatever the token, so a cancellation is always told as an uninstall's, with what is left.
        return Task.Run(() => UninstallOrLeftAsync(game, lines, cancellationToken), CancellationToken.None);
    }

    /// <summary>
    /// "Check versions" over <paramref name="games"/>: each game's recorded components against what installing again would take
    /// now, and its files against the folder. Asks the network, writes nothing, takes no lock. A game with no executable is left
    /// out: there is nothing to install again.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<IReadOnlyList<GameVersions>> CheckVersionsAsync(IReadOnlyList<GameView> games, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        return Task.Run(
            () => _engines.VersionCheck(cancellationToken).CheckAsync(GameView.VersionChecks(games), cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Finishes, under the job lock, a transaction an earlier run left open in <paramref name="game"/>'s install folder, and
    /// nothing else. Null when there was none or it was finished; a refusal or the failure otherwise, as the transaction gives it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the record was read.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<InstallOutcome?> RecoverAsync(GameEntry game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        return _runs.RunAsync(LockedRuns.Jobs.Recovery, game, () => _engines.RecoverAsync(game, cancellationToken), cancellationToken);
    }

    /// <summary>The DLSS update: a game's runtimes read, NVIDIA's newest asked, the update, restore original, "keep its own" and update all.</summary>
    public GameDlss Dlss { get; }

    /// <summary>
    /// Deletes, under the job lock, the layer folder's files no registration needs any more, which an uninstall left because a
    /// running program held them: what the app does at start.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for the lock.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task CleanUpLayerFilesAsync(CancellationToken cancellationToken) =>
        _runs.RunAsync(LockedRuns.Jobs.LayerCleanUp, () => _engines.Transaction().CleanUpLayerFilesAsync(), cancellationToken);

    public void Dispose() => _pieces.Dispose();

    // The uninstall under the job lock; cancelled, while waiting or between two paths, with what the record still lists and,
    // when its transaction rolled back, how it ended.
    private async Task<UninstallOutcome> UninstallOrLeftAsync(GameEntry game, IProgress<string>? lines, CancellationToken cancellationToken)
    {
        try
        {
            return await _runs.RunAsync(LockedRuns.Jobs.Uninstall, game, () => _engines.UninstallAsync(game, lines, cancellationToken), cancellationToken);
        }
        catch (OperationCanceledException cancelled) when (cancellationToken.IsCancellationRequested)
        {
            throw await _engines.CancelledAsync(game, cancelled);
        }
    }
}
