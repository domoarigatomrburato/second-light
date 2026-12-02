using SecondLight.Core.Install;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The game's original again (install.md, "Backups of the game's own files"): a launcher verified its files and put the game's own
/// back over ours. The valid backup is kept and the file written over on install; the file stays and the redundant backup goes on
/// release and on uninstall; never a superseded copy.
/// </summary>
[TestClass]
public sealed class OriginalAgainTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task On_install_the_backup_is_kept_and_the_file_written_over()
    {
        using TransactionBed bed = await VerifiedAsync();

        _ = await bed.CommitAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);

        Assert.IsTrue(bed.Holds(Dlss, RouteDlss) && bed.Holds(LayerDisk.Backup(Dlss), GameDlss));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.IsTrue(await bed.OriginalIsAsync(Dlss, GameDlss, Ct));
    }

    [TestMethod]
    public async Task On_release_the_file_stays_and_the_redundant_backup_goes()
    {
        using TransactionBed bed = await VerifiedAsync();

        InstallCommitted committed = await bed.CommitAsync(bed.Route(), Ct);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.DoesNotContain(Dlss, await bed.EntriesAsync(Ct));
        Assert.DoesNotContain("superseded", string.Join("|", committed.Notes));
    }

    [TestMethod]
    public async Task On_uninstall_the_file_stays_and_the_redundant_backup_goes()
    {
        using TransactionBed bed = await VerifiedAsync();

        _ = await bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.IsNull(await bed.FindAsync(Ct));
    }

    // A route install that placed its own nvngx_dlss.dll, then the game's own put back over it by a launcher.
    private async Task<TransactionBed> VerifiedAsync()
    {
        TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);
        bed.Write(Dlss, GameDlss);
        return bed;
    }
}
