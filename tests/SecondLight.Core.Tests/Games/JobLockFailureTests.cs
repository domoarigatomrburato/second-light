using SecondLight.Core.Games;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// The job lock when something goes wrong around it (platform.md, "Jobs"): a waiting callback that throws fails its job and
/// leaves the lock free; a lock an elevated copy of the tool made refuses every writing job with one exception that says so.
/// </summary>
[TestClass]
public sealed class JobLockFailureTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_waiting_callback_that_throws_fails_the_job_and_leaves_the_lock_free()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);

        InvalidOperationException thrown = await ThrownWhileHeldAsync(bed, view);
        WaitRecorder waiting = new();
        await bed.Service(waiting).CleanUpLayerFilesAsync(Ct);

        Assert.AreEqual("the window is gone", thrown.Message);
        Assert.AreEqual(0, waiting.Count);
    }

    [TestMethod]
    public async Task A_lock_an_elevated_copy_made_refuses_every_writing_job_saying_so()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);

        IReadOnlyList<JobLockRefusedException> refused = await RefusedJobs.EachAsync(RefusedJobs.Service(bed), view, Ct);

        Assert.HasCount(4, refused);
        Assert.IsTrue(refused.All(refusal => refusal.Message.Contains("as administrator", StringComparison.Ordinal)), refused[0].Message);
        Assert.IsTrue(refused.All(refusal => refusal.InnerException is UnauthorizedAccessException));
    }

    // What an uninstall whose waiting callback throws fails with, while another job holds the lock, released after.
    private async Task<InvalidOperationException> ThrownWhileHeldAsync(ServiceBed bed, GameView view)
    {
        await using IAsyncDisposable holder = await bed.HoldAsync("install on Another Game", Ct);
        return await Assert.ThrowsAsync<InvalidOperationException>(
            () => bed.Service(new ThrowingWaiting("the window is gone")).UninstallAsync(view.Entry, null, Ct));
    }

    // A waiting callback that throws, on the job lock's own thread.
    private sealed class ThrowingWaiting(string message) : IProgress<JobWaiting>
    {
        public void Report(JobWaiting value) => throw new InvalidOperationException(message);
    }
}

/// <summary>Every writing job of a service whose job lock refuses it.</summary>
internal static class RefusedJobs
{
    /// <summary>A new service of <paramref name="bed"/> whose job lock cannot be opened, as when an elevated copy of the tool made it with its access list.</summary>
    public static GameService Service(ServiceBed bed) => bed.ServiceOpening(_ => throw new UnauthorizedAccessException("Access to the path is denied."));

    /// <summary>The refusal of each writing job on <paramref name="view"/>'s game: the install, the uninstall, the recovery, the clean-up.</summary>
    public static async Task<IReadOnlyList<JobLockRefusedException>> EachAsync(GameService service, GameView view, CancellationToken cancellationToken) =>
    [
        await Assert.ThrowsAsync<JobLockRefusedException>(() => service.InstallAsync(view, RouteId.Bridge, cancellationToken)),
        await Assert.ThrowsAsync<JobLockRefusedException>(() => service.UninstallAsync(view.Entry, null, cancellationToken)),
        await Assert.ThrowsAsync<JobLockRefusedException>(() => service.RecoverAsync(view.Entry, cancellationToken)),
        await Assert.ThrowsAsync<JobLockRefusedException>(() => service.CleanUpLayerFilesAsync(cancellationToken)),
    ];
}
