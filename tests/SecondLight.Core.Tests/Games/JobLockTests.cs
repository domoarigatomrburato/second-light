using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// The job lock (platform.md, "Jobs"): a writing job waits while another holds the lock, in this process or another, and is
/// told once what the holder does; cancelling stops the wait; a holder that died leaves the lock free; the preview and the
/// version check write nothing and run beside a job.
/// </summary>
[TestClass]
public sealed class JobLockTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_second_writer_waits_for_the_holder_and_is_told_once_what_it_does()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        IAsyncDisposable holder = await bed.HoldAsync("install on Another Game", Ct);
        WaitRecorder waiting = new();

        Task<UninstallOutcome> uninstall = bed.Service(waiting).UninstallAsync(view.Entry, null, Ct);
        JobWaiting told = await waiting.Told.WaitAsync(Ct);
        bool waited = !uninstall.IsCompleted;
        await holder.DisposeAsync();

        Assert.AreEqual("install on Another Game", told.Holder);
        Assert.IsTrue(waited);
        Assert.IsInstanceOfType<UninstallFinished>(await uninstall);
        Assert.AreEqual(1, waiting.Count);
    }

    [TestMethod]
    public async Task Cancelling_stops_the_wait_for_the_lock()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        await using IAsyncDisposable holder = await bed.HoldAsync("uninstall on Another Game", Ct);
        WaitRecorder waiting = new();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        Task<UninstallOutcome> uninstall = bed.Service(waiting).UninstallAsync(view.Entry, null, cancel.Token);
        _ = await waiting.Told.WaitAsync(Ct);
        await cancel.CancelAsync();

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => uninstall);
    }

    [TestMethod]
    public async Task A_holder_that_died_leaves_the_lock_free()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        DeadOwners.Abandon(bed.LockName);
        WaitRecorder waiting = new();

        UninstallOutcome outcome = await bed.Service(waiting).UninstallAsync(view.Entry, null, Ct);

        Assert.IsInstanceOfType<UninstallFinished>(outcome);
        Assert.AreEqual(0, waiting.Count);
    }

    [TestMethod]
    public async Task The_preview_runs_beside_a_job()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        await using IAsyncDisposable holder = await bed.HoldAsync("install on Another Game", Ct);

        RoutePreview preview = await bed.PreviewAsync(view, RouteId.Bridge, Ct);

        Assert.IsTrue(preview.Check.CanInstall);
    }

    [TestMethod]
    public async Task The_version_check_runs_beside_a_job()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        await using IAsyncDisposable holder = await bed.HoldAsync("install on Another Game", Ct);

        IReadOnlyList<GameVersions> versions = await bed.Service().CheckVersionsAsync([view], Ct);

        Assert.AreEqual(VersionCheckOutcome.NoRecord, versions.Single().Outcome);
    }

    [TestMethod]
    public async Task Two_jobs_of_one_process_run_one_after_the_other()
    {
        using ServiceBed bed = new(testContext);
        GameView view = await bed.ReadAsync(Ct);
        WaitRecorder waiting = new();

        (JobWaiting told, UninstallOutcome uninstalled) = await TwoJobs.InstallThenUninstallAsync(bed.Service(waiting), view, waiting, Ct);

        Assert.AreEqual($"install on {view.Entry.Name}", told.Holder);
        Assert.IsTrue(uninstalled is UninstallFinished { WithoutRecord: false });
    }

    [TestMethod]
    public async Task Jobs_back_to_back_in_one_process_never_wait_for_each_other()
    {
        using ServiceBed bed = new(testContext);
        WaitRecorder waiting = new();
        GameService service = bed.Service(waiting);

        for (int job = 0; job < 20; job++)
        {
            await service.CleanUpLayerFilesAsync(Ct);
        }

        Assert.AreEqual(0, waiting.Count);
    }
}
