using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>
/// The games service's DLSS update of one game (dlss-updates.md): reading its runtimes writes nothing, takes no lock and asks
/// nothing of the network; NVIDIA's newest is asked apart; the update and restore original each hold the job lock for their
/// whole run.
/// </summary>
public sealed class GameDlss
{
    private const string UpdateJob = "DLSS update";
    private const string RestoreJob = "DLSS restore";

    private readonly DlssJobs _jobs;
    private readonly Func<string, GameEntry, CancellationToken, Task<IDisposable>> _take;

    /// <param name="jobs">The reads and jobs.</param>
    /// <param name="take">Takes the service's job lock for a job on a game.</param>
    internal GameDlss(DlssJobs jobs, Func<string, GameEntry, CancellationToken, Task<IDisposable>> take)
    {
        _jobs = jobs;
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
        return Task.Run(() => _jobs.ReadRuntimesAsync(game, cancellationToken), cancellationToken);
    }

    /// <summary>NVIDIA's newest DLSS runtimes, by the versions stamped in its files at its newest tag. Asks the network; takes no lock.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<NewestRuntimes> NewestRuntimesAsync(CancellationToken cancellationToken) =>
        Task.Run(() => _jobs.NewestRuntimesAsync(cancellationToken), cancellationToken);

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
        return Task.Run(
            async () =>
            {
                using IDisposable held = await _take(UpdateJob, request.Game, cancellationToken);
                return await _jobs.UpdateDlssAsync(request, progress, cancellationToken);
            },
            cancellationToken);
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
        return Task.Run(
            async () =>
            {
                using IDisposable held = await _take(RestoreJob, game, cancellationToken);
                return await _jobs.RestoreDlssAsync(game, families, cancellationToken);
            },
            cancellationToken);
    }
}
