using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.DlssUpdates;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// Restore original (dlss-updates.md): the DLSS update's layer taken back, all of it or the paths asked, as one transaction that
/// keeps the rest of the record and deletes it when nothing remains. Each row of its table, at the record level, over the update
/// of both runtimes with <c>nvngx_dlss.dll</c> taken back and <c>nvngx_dlssg.dll</c> kept.
/// </summary>
[TestClass]
public sealed class LayerRestoreTests(TestContext testContext)
{
    private const string Kept = $"{Dlssg} update";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task All_of_the_update_taken_back_puts_the_games_own_back_and_deletes_the_record()
    {
        using TransactionBed untouched = New();
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct);

        await bed.AssertSameAsync(untouched, "the update taken back", Ct);
        Assert.AreEqual($"restored: {Dlss} (the game's own file)|restored: {Dlssg} (the game's own file)", string.Join("|", finished.Lines));
        Assert.IsTrue(finished.Complete, finished.Message);
    }

    [TestMethod]
    public async Task The_file_as_written_with_its_backup_gets_the_games_own_back()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
        Assert.AreEqual($"restored: {Dlss} (the game's own file)", string.Join("|", finished.Lines));
    }

    [TestMethod]
    public async Task The_file_gone_with_its_backup_gets_the_games_own_back()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Delete(Dlss);

        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task The_games_original_again_stays_and_its_redundant_backup_is_deleted()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Write(Dlss, GameDlss);

        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task Another_file_stays_and_the_backup_is_superseded()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Write(Dlss, PatchedDlss);

        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(bed.Holds(Dlss, PatchedDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        string superseded = bed.Superseded(Dlss);
        Assert.IsTrue(bed.Holds(Path.Join(Path.GetDirectoryName(Dlss), superseded), GameDlss), superseded);
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task The_games_original_again_beside_a_changed_backup_stays_the_backup_left_as_it_is()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Write(Dlss, GameDlss);
        bed.Write(LayerDisk.Backup(Dlss), PatchedDlss);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && bed.Holds(LayerDisk.Backup(Dlss), PatchedDlss));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
        Assert.AreEqual($"{Dlss} is the game's own again; {Dlss}.second-light-backup is not the file that was recorded and is left as it is", string.Join("|", finished.Lines));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "the file as written")]
    [DataRow(true, DisplayName = "another file")]
    public async Task A_changed_backup_beside_a_file_not_the_games_own_refuses_the_whole_restore_before_any_write(bool another)
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        if (another)
        {
            bed.Write(Dlss, PatchedDlss);
        }

        bed.Write(LayerDisk.Backup(Dlss), NewerDlss);
        TreeSnapshot before = bed.Snapshot();

        UninstallOutcome outcome = await bed.TakeBackAsync(RecordLayer.DlssUpdate, Ct);

        Assert.IsTrue(outcome is UninstallRefused { Reason: UninstallRefusal.BackupChanged, Path: Dlss }, outcome.ToString());
        Assert.AreEqual("The backup of Engine/Plugins/DLSS/Win64/nvngx_dlss.dll is not the file that was recorded, so nothing was changed. Verify the game's files in its launcher, then try again.", ((UninstallRefused)outcome).Text);
        before.AssertSame(bed.Snapshot());
    }

    [TestMethod]
    public async Task The_file_as_written_with_its_backup_gone_is_removed_and_its_entry_dropped()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Delete(LayerDisk.Backup(Dlss));

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsFalse(bed.Exists(Dlss));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
        Assert.Contains("its backup was missing", string.Join("|", finished.Lines));
    }

    [TestMethod]
    [DataRow(true, DisplayName = "another file")]
    [DataRow(false, DisplayName = "the file gone too")]
    public async Task With_the_backup_gone_a_file_not_ours_stays_and_the_entry_is_dropped(bool another)
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        if (another)
        {
            bed.Write(Dlss, PatchedDlss);
        }
        else
        {
            bed.Delete(Dlss);
        }

        bed.Delete(LayerDisk.Backup(Dlss));

        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.AreEqual(another, bed.Holds(Dlss, PatchedDlss));
        Assert.AreEqual(another, bed.Exists(Dlss));
        Assert.AreEqual(Kept, await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task No_entry_of_the_update_for_the_paths_asked_changes_nothing()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        TreeSnapshot before = bed.Snapshot();

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct, Program);

        Assert.AreEqual(0, finished.Removed);
        before.AssertSame(bed.Snapshot());
    }

    [TestMethod]
    public async Task A_running_game_refuses_the_restore()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        _ = bed.Processes.Run(bed.Tree.PathOf(Program));

        DlssRestoreOutcome outcome = await bed.RestoreAsync(Ct);

        Assert.AreEqual(DlssRefusalKind.Running, outcome.Refusal?.Kind, outcome.Refusal?.Text);
        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss));
    }

}
