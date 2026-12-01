using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Games;

/// <summary>What a job waiting for the lock was told, and how often.</summary>
internal sealed class WaitRecorder : IProgress<JobWaiting>
{
    private readonly TaskCompletionSource<JobWaiting> _told = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _count;

    /// <summary>The first thing told.</summary>
    public Task<JobWaiting> Told => _told.Task;

    /// <summary>How many times it was told.</summary>
    public int Count => _count;

    public void Report(JobWaiting value)
    {
        _ = Interlocked.Increment(ref _count);
        _ = _told.TrySetResult(value);
    }
}

/// <summary>Downloads that stop at their first progress until the test lets them go on: a job held part way.</summary>
internal sealed class HeldDownloads : IProgress<DownloadProgress>, IDisposable
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim _released = new();

    /// <summary>Done once the first download reported progress.</summary>
    public Task Started => _started.Task;

    /// <summary>Lets the downloads go on.</summary>
    public void Release() => _released.Set();

    public void Report(DownloadProgress value)
    {
        _ = _started.TrySetResult();
        _released.Wait();
    }

    public void Dispose()
    {
        _released.Set();
        _released.Dispose();
    }
}

/// <summary>Two jobs of one service at once: an install held at its first download, and an uninstall started meanwhile.</summary>
internal static class TwoJobs
{
    /// <summary>
    /// Starts an install of the bridge route into <paramref name="view"/>'s game, holds it at its first download, starts an
    /// uninstall, lets the install go on once the uninstall was told it waits, and returns what it was told and how it ended.
    /// </summary>
    public static async Task<(JobWaiting Told, UninstallOutcome Uninstalled)> InstallThenUninstallAsync(GameService service, GameView view, WaitRecorder waiting, CancellationToken cancellationToken)
    {
        using HeldDownloads downloads = new();
        Task<RouteInstallOutcome> install = service.InstallAsync(view, RouteId.Bridge, downloads, cancellationToken);
        await downloads.Started.WaitAsync(cancellationToken);
        Task<UninstallOutcome> uninstall = service.UninstallAsync(view.Entry, null, cancellationToken);
        JobWaiting told = await waiting.Told.WaitAsync(cancellationToken);
        downloads.Release();
        Assert.IsInstanceOfType<RouteTransactionRan>(await install);
        return (told, await uninstall);
    }
}
