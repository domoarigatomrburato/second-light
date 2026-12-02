using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>Takes the service's job lock for <paramref name="job"/> on <paramref name="game"/>; disposing the answer releases it.</summary>
internal delegate Task<IDisposable> JobLockTaker(string job, GameEntry game, CancellationToken cancellationToken);

/// <summary>
/// The games service's DLSS update of one game (dlss-updates.md): reading its runtimes writes nothing, takes no lock and asks
/// nothing of the network; NVIDIA's newest is asked apart; the update and restore original each hold the job lock for their
/// whole run.
/// </summary>
public sealed class GameDlss
{
    private readonly ServiceHost _host;
    private readonly JobSources _sources;
    private readonly FolderJobs _folders;
    private readonly InstallRecords _records;
    private readonly JobLockTaker _take;

    /// <param name="parts">The service's process-wide pieces the reads and jobs are built over.</param>
    /// <param name="take">Takes the service's job lock for a job on a game.</param>
    internal GameDlss(JobParts parts, JobLockTaker take)
    {
        _host = parts.Host;
        _sources = parts.Sources;
        _folders = parts.Folders;
        _records = parts.Records;
        _take = take;
    }

    /// <summary>
    /// The DLSS runtimes of <paramref name="game"/>, each with its state, read from the record and the disk. Writes nothing,
    /// hashes nothing, takes no lock and asks nothing of the network: whether a file is behind is
    /// <see cref="GameRuntime.IsBehind"/> against <see cref="NewestRuntimesAsync"/>'s answer, asked apart.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameRuntimeStates> ReadRuntimesAsync(GameEntry game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Task.Run(
            async () => await RuntimeStateReader.ReadAsync(game.Folder, game.RecordFolder, await _records.FindAsync(game.RecordFolder, cancellationToken), _host.Loggers.CreateLogger<GameService>(), cancellationToken),
            cancellationToken);
    }

    /// <summary>NVIDIA's newest DLSS runtimes, by the versions stamped in its files at its newest tag. Asks the network; takes no lock.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<NewestRuntimes> NewestRuntimesAsync(CancellationToken cancellationToken) =>
        Task.Run(() => _sources.Nvidia(cancellationToken).Stamps.GetAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Updates <paramref name="request"/>'s game's DLSS runtimes to NVIDIA's newest as one job, under the job lock: one transaction
    /// of the DLSS update layer that commits whole or rolls back whole.
    /// </summary>
    /// <param name="request">The game, the families asked and whether an anti-cheat is allowed.</param>
    /// <param name="progress">Where the transaction reports its steps.</param>
    /// <param name="cancellationToken">Stops the wait for the lock, or the update: during the transaction, rolled back.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<DlssUpdateOutcome> UpdateAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Game, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Families, nameof(request));
        DlssUpdateRequest named = request with { Families = Named(request.Families) };
        return LockedAsync(GameService.Jobs.DlssUpdate, request.Game, () => RunUpdateAsync(named, progress, cancellationToken), cancellationToken);
    }

    // The update in a new run of NVIDIA's stamps and list.
    private Task<DlssUpdateOutcome> RunUpdateAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, NvidiaRuntimes runtimes) = _sources.Nvidia(cancellationToken);
        return new DlssUpdate(_folders.Dlss(), stamps, runtimes, _sources.Files()).RunAsync(request, progress, cancellationToken);
    }

    /// <summary>
    /// Puts back, under the job lock, the game's own runtimes of <paramref name="families"/> (every family when empty) that the
    /// DLSS update replaced: one transaction that commits whole or rolls back whole.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<DlssRestoreOutcome> RestoreAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(families);
        IReadOnlyCollection<RuntimeFamily> named = Named(families);
        return LockedAsync(GameService.Jobs.DlssRestore, game, () => new DlssRestore(_folders.Dlss()).RunAsync(game, named, cancellationToken), cancellationToken);
    }

    // Every family when none is named.
    private static IReadOnlyCollection<RuntimeFamily> Named(IReadOnlyCollection<RuntimeFamily> families) => families.Count == 0 ? RuntimeFamilies.All : families;

    // run on the thread pool, under the job lock for job on game.
    private Task<T> LockedAsync<T>(string job, GameEntry game, Func<Task<T>> run, CancellationToken cancellationToken) =>
        Task.Run(
            async () =>
            {
                using IDisposable held = await _take(job, game, cancellationToken);
                return await run();
            },
            cancellationToken);
}
