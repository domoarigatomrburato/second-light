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
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Removing_DLSS_5_after_a_crashed_first_install_rolls_it_back_as_the_uninstall_does()
    {
        using TransactionBed bed = New();
        Assert.AreEqual(InstallState.Installing, (await CrashedFirstInstallAsync(bed, Ct))?.State);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.IsTrue(finished is { Recovered: true, Removed: 0, Lines: [], WithoutRecord: false, Complete: true }, finished.ToString());
        Assert.IsTrue(await bed.FindAsync(Ct) is null && !bed.Exists(RouteDxgi));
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
}
