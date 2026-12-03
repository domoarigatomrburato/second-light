using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>Removing the DLSS 5 install over a record an install left open (install.md, "Layers"): recovered as the uninstall recovers it.</summary>
[TestClass]
public sealed class TakeBackRecoveryTests(TestContext testContext)
{
    private static readonly int[] _growingWaits = [400, 800, 1200, 1600];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Removing_DLSS_5_after_a_crashed_first_install_rolls_it_back_as_the_uninstall_does()
    {
        using TransactionBed bed = New();
        Assert.AreEqual(InstallState.Installing, (await CrashedFirstInstallAsync(bed, Ct))?.State);

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(finished is { Recovered: true, Removed: 0, Lines: [], WithoutRecord: false, Complete: true }, finished.ToString());
        Assert.IsTrue(await bed.FindAsync(Ct) is null && !bed.Exists(RouteDxgi));
    }

    [TestMethod]
    public async Task Removing_DLSS_5_after_a_crashed_first_install_drops_the_per_game_state()
    {
        using TransactionBed bed = New();
        _ = await CrashedFirstInstallAsync(bed, Ct);
        bed.SetAttempts();

        _ = await bed.UninstallFinishedAsync(Ct);

        Assert.AreEqual(0, bed.Attempts(), "nothing of the install is left: its per-game state goes with it");
    }

    [TestMethod]
    public async Task A_file_held_for_a_moment_during_that_rollback_is_tried_with_the_uninstall_s_growing_waits()
    {
        using TransactionBed bed = New();
        _ = await CrashedFirstInstallAsync(bed, Ct);
        bed.Seam = new HeldForTries(bed.Tree.PathOf(RouteDxgi), tries: 4).Seam;

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        CollectionAssert.AreEqual(_growingWaits, bed.WaitsInMilliseconds());
        Assert.IsTrue(finished.Complete && !bed.Exists(RouteDxgi) && await bed.FindAsync(Ct) is null, finished.ToString());
    }

    [TestMethod]
    public async Task A_game_started_after_the_removal_s_own_check_leaves_an_open_install_over_the_update_as_it_is()
    {
        using TransactionBed bed = await CrashedRouteOverUpdateAsync(Ct);
        string program = bed.Tree.PathOf(Program);
        _ = bed.Processes.RunAtListing(2, program);

        UninstallOutcome outcome = await bed.UninstallAsync(Ct);

        Assert.IsTrue(outcome is UninstallRefused { Reason: UninstallRefusal.GameRunning } refused && refused.Program == program, outcome.ToString());
        Assert.AreEqual(InstallState.Installing, (await bed.FindAsync(Ct))?.State);
    }

    // The update installed, then the route's install over it crashed, its rollback too: the record left open over the update.
    private static async Task<TransactionBed> CrashedRouteOverUpdateAsync(CancellationToken cancellationToken)
    {
        TransactionBed bed = await InstalledAsync(route: false, cancellationToken);
        bed.Steps = CrashPoints.After(2);
        _ = await bed.InstallAsync(bed.Route(), cancellationToken);
        bed.Steps = NoWriteSteps.Instance;
        return bed;
    }

    // The route's first install crashed just before its commit, its record left open.
    private static async Task<RecordedInstall?> CrashedFirstInstallAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        CommitWatch watch = new();
        using (TransactionBed twin = New())
        {
            twin.Steps = watch;
            _ = await twin.CommitAsync(twin.Route(), cancellationToken);
            watch.Before(new(WriteKind.SaveRecord, "the run's end"));
        }

        bed.Steps = CrashPoints.After(watch.Commit - 1);
        _ = await bed.InstallAsync(bed.Route(), cancellationToken);
        bed.Steps = NoWriteSteps.Instance;
        return await bed.FindAsync(cancellationToken);
    }

    // A file another program holds for its first tries: each change to it fails with a sharing violation that many times.
    private sealed class HeldForTries(string path, int tries)
    {
        private int _left = tries;

        public DiskSeam Seam => SimulatedCrashDisk.Seam with
        {
            Move = (from, to) =>
            {
                Check(from);
                Check(to);
                File.Move(from, to, overwrite: false);
            },
            Delete = path =>
            {
                Check(path);
                File.Delete(path);
            },
            Replace = (from, to) =>
            {
                Check(from);
                Check(to);
                File.Move(from, to, overwrite: true);
            },
        };

        private void Check(string at)
        {
            if (_left > 0 && string.Equals(Path.GetFullPath(at), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            {
                _left--;
                throw new IOException($"The process cannot access the file '{at}' because it is being used by another process.", unchecked((int)0x80070020));
            }
        }
    }
}
