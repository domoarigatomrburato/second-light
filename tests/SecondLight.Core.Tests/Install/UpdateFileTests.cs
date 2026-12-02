using SecondLight.Core.Install;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>What the DLSS update does to each file (dlss-updates.md, "What happens to each file"), at the record level.</summary>
[TestClass]
public sealed class UpdateFileTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_games_own_file_is_backed_up_as_the_games_own_then_written()
    {
        using TransactionBed bed = New();

        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss) && bed.Holds(LayerDisk.Backup(Dlss), GameDlss) && bed.Holds(LayerDisk.Backup(Dlssg), GameDlssg));
        Assert.AreEqual($"{Dlss} update|{Dlssg} update", await bed.LayersAsync(Ct));
        Assert.IsTrue(await bed.OriginalIsAsync(Dlss, GameDlss, Ct));
    }

    [TestMethod]
    public async Task Over_the_file_as_the_update_wrote_it_the_new_build_is_written_and_the_backup_stays()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        _ = await bed.CommitAsync(bed.Update(PlanBeds.Place(Dlss, NewerDlss), new KeepEntry(Dlssg)), Ct);

        Assert.IsTrue(bed.Holds(Dlss, NewerDlss) && bed.Holds(LayerDisk.Backup(Dlss), GameDlss));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.AreEqual($"{Dlssg} update|{Dlss} update", await bed.LayersAsync(Ct));
        Assert.IsTrue(await bed.OriginalIsAsync(Dlss, GameDlss, Ct));
    }

    [TestMethod]
    public async Task Over_the_games_original_again_the_new_build_is_written_and_the_backup_stays_with_no_superseded_copy()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);
        bed.Write(Dlss, GameDlss);

        _ = await bed.CommitAsync(bed.Update(PlanBeds.Place(Dlss, NewerDlss)), Ct);

        Assert.IsTrue(bed.Holds(Dlss, NewerDlss) && bed.Holds(LayerDisk.Backup(Dlss), GameDlss));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.IsTrue(await bed.OriginalIsAsync(Dlss, GameDlss, Ct));
    }

    [TestMethod]
    public async Task Over_another_file_the_old_backup_is_superseded_and_the_file_there_now_backed_up()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);
        bed.Write(Dlss, PatchedDlss);

        _ = await bed.CommitAsync(bed.Update(PlanBeds.Place(Dlss, NewerDlss)), Ct);

        Assert.IsTrue(bed.Holds(Dlss, NewerDlss) && bed.Holds(LayerDisk.Backup(Dlss), PatchedDlss));
        string superseded = bed.Superseded(Dlss);
        Assert.IsTrue(bed.Holds(Path.Join(Path.GetDirectoryName(Dlss), superseded), GameDlss), superseded);
        Assert.IsTrue(await bed.OriginalIsAsync(Dlss, PatchedDlss, Ct));
    }

    [TestMethod]
    public async Task A_file_under_the_backup_name_the_record_does_not_list_is_not_trusted()
    {
        using TransactionBed bed = New();
        bed.Write(LayerDisk.Backup(Dlss), PatchedDlss);

        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss) && bed.Holds(LayerDisk.Backup(Dlss), GameDlss));
        Assert.AreEqual("", bed.HeldFiles());
    }

    [TestMethod]
    public async Task An_update_naming_a_file_the_DLSS_5_install_placed_is_a_plan_conflict_refused_before_any_write()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);
        TreeSnapshot before = bed.Snapshot();

        InstallRefused refused = await bed.InstallAsAsync<InstallRefused>(bed.UpdateBoth(), Ct);

        Assert.AreEqual(InstallRefusal.PlanConflict, refused.Reason);
        before.AssertSame(bed.Snapshot());
    }

    [TestMethod]
    public async Task An_update_whose_file_s_folder_is_missing_is_a_plan_conflict_refused_before_any_write()
    {
        using TransactionBed bed = New();
        TreeSnapshot before = bed.Snapshot();

        InstallRefused refused = await bed.InstallAsAsync<InstallRefused>(bed.Update(PlanBeds.Place("Engine/Plugins/Streamline/Win64/nvngx_dlss.dll", NvidiaDlss)), Ct);

        Assert.AreEqual(InstallRefusal.PlanConflict, refused.Reason, "the update only replaces files that exist: the folders are the DLSS 5 install's to create");
        before.AssertSame(bed.Snapshot());
    }
}
