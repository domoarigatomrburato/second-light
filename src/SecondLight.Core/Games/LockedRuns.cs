using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>The service's jobs run on the thread pool under the job lock, each saying what it does to a job that waits.</summary>
/// <param name="lockName">The job lock's name, the same in every process of the tool.</param>
/// <param name="dataFolder">The tool's data folder, where the holder's note is.</param>
/// <param name="openLock">Opens the job lock.</param>
internal sealed class LockedRuns(string lockName, string dataFolder, Func<string, Mutex> openLock)
{
    private readonly JobLock _lock = new(lockName, Path.Join(dataFolder, JobLock.NoteName), openLock);

    /// <summary>Told once when a job finds the job lock held, before it waits.</summary>
    public IProgress<JobWaiting>? Waiting { get; set; }

    /// <summary>Runs <paramref name="run"/> on the thread pool, under the job lock for <paramref name="job"/> on <paramref name="game"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for the lock, or during the run.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: nothing ran.</exception>
    public Task<T> RunAsync<T>(string job, GameEntry game, Func<Task<T>> run, CancellationToken cancellationToken) =>
        Task.Run(
            async () =>
            {
                using IDisposable held = await TakeAsync(job, game, cancellationToken);
                return await run();
            },
            cancellationToken);

    /// <summary>Runs <paramref name="run"/> on the thread pool, under the job lock for <paramref name="doing"/>, a job on no game.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for the lock.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: nothing ran.</exception>
    public Task RunAsync(string doing, Func<Task> run, CancellationToken cancellationToken) =>
        Task.Run(
            async () =>
            {
                using IDisposable held = await _lock.TakeAsync(doing, Waiting, cancellationToken);
                await run();
            },
            cancellationToken);

    /// <summary>Takes the job lock for <paramref name="job"/> on <paramref name="game"/>; disposing the answer releases it.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock.</exception>
    public Task<IDisposable> TakeAsync(string job, GameEntry game, CancellationToken cancellationToken) =>
        _lock.TakeAsync($"{job} on {game.Name}", Waiting, cancellationToken);

    /// <summary>The jobs as the lock's note names them.</summary>
    internal static class Jobs
    {
        public const string DlssUpdate = "DLSS update";
        public const string DlssRestore = "DLSS restore";
        public const string DlssUpdateAll = "update all";
        public const string Install = "install";
        public const string Uninstall = "uninstall";
        public const string Recovery = "recovery";
        public const string LayerCleanUp = "layer file clean-up";
    }
}
