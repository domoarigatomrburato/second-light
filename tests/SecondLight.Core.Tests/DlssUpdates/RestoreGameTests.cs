using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>Restore original through the games service (dlss-updates.md, "Restore original"): each row of its table, after an update of <c>nvngx_dlss.dll</c> 3.7.20.</summary>
[TestClass]
public sealed class RestoreGameTests(TestContext testContext)
{

    [TestMethod]
    public async Task The_file_as_written_with_its_backup_gets_the_games_own_back_and_the_backup_deleted()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: 310.4.0 -> 3.7.20", outcome.Restored());
        Assert.IsTrue(outcome.Restored.Single().Restored);
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
        Assert.IsFalse(File.Exists(Backup(bed)));
        Assert.AreEqual("", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task A_file_gone_with_its_backup_gets_the_games_own_back()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        File.Delete(bed.PathOf(Dlss));

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: missing -> 3.7.20", outcome.Restored());
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task The_games_original_again_stays_and_its_redundant_backup_is_deleted()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.7.20"), testContext.CancellationToken);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: the game's own 3.7.20 was already back", outcome.Restored());
        Assert.IsFalse(outcome.Restored.Single().Restored);
        Assert.IsFalse(File.Exists(Backup(bed)));
    }

    [TestMethod]
    public async Task Another_file_stays_and_the_backup_is_superseded()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.8.10"), testContext.CancellationToken);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: nvngx_dlss.dll: changed to 3.8.10 since the update - left as it is; the earlier original is kept as nvngx_dlss.dll.second-light-superseded", outcome.Restored());
        Assert.AreEqual("3.8.10", await bed.VersionAsync(Dlss));
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss + RecordNames.SupersededSuffix));
    }

    [TestMethod]
    public async Task The_games_original_again_with_a_changed_backup_leaves_both_and_drops_the_entry()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.7.20"), testContext.CancellationToken);
        await File.WriteAllBytesAsync(Backup(bed), Dll("1.0.0"), testContext.CancellationToken);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual($"SuperResolution nvngx_dlss.dll: nvngx_dlss.dll is the game's own again; nvngx_dlss.dll{RecordNames.BackupSuffix} is not the file that was recorded and is left as it is", outcome.Restored());
        Assert.AreEqual("1.0.0", await bed.VersionAsync(Install.LayerDisk.Backup(Dlss)));
        Assert.AreEqual("", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task The_file_as_written_with_a_changed_backup_refuses_the_whole_restore()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(Backup(bed), Dll("1.0.0"), testContext.CancellationToken);
        TreeSnapshot before = bed.Folder();

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual(DlssRefusalKind.BackupChanged, outcome.Refusal?.Kind);
        StringAssert.Contains(outcome.Refusal!.Text, "is not the file that was recorded, so nothing was changed", StringComparison.Ordinal);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task The_file_as_written_with_its_backup_gone_is_removed_and_the_entry_dropped()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        File.Delete(Backup(bed));

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: the backup of the game's own nvngx_dlss.dll is gone, so the updated file was removed. Verify the game's files in its launcher to get the original back.", outcome.Restored());
        Assert.IsFalse(File.Exists(bed.PathOf(Dlss)));
        Assert.AreEqual("", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task Another_file_with_its_backup_gone_stays()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        File.Delete(Backup(bed));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.8.10"), testContext.CancellationToken);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: the backup of the game's own nvngx_dlss.dll is gone - the 3.8.10 there now stays", outcome.Restored());
        Assert.AreEqual("3.8.10", await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task Both_gone_drops_the_entry()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        File.Delete(Backup(bed));
        File.Delete(bed.PathOf(Dlss));

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: nvngx_dlss.dll and its backup are both gone. Verify the game's files in its launcher to get it back.", outcome.Restored());
        Assert.AreEqual("", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task Only_the_families_asked_are_taken_back()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        _ = await bed.UpdatedAsync();

        DlssRestoreOutcome outcome = await bed.RestoreAsync(RuntimeFamily.FrameGeneration);

        Assert.AreEqual("FrameGeneration nvngx_dlssg.dll: 310.5.2 -> 3.5.0", outcome.Restored());
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
        Assert.AreEqual("nvngx_dlss.dll update", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task An_entry_recorded_with_a_backslash_is_taken_back_on_every_host()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At("sub/" + Dlss, "3.7.20"));
        await bed.EditRecordAsync(record => record with { Entries = [.. record.Entries.Select(entry => entry.Path == "sub/" + Dlss ? entry with { Path = @"sub\" + Dlss } : entry)] });

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual(@"SuperResolution sub\nvngx_dlss.dll: 310.4.0 -> 3.7.20", outcome.Restored());
        Assert.AreEqual("3.7.20", await bed.VersionAsync("sub/" + Dlss));
    }

    [TestMethod]
    public async Task No_entry_for_the_families_asked_does_nothing()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        TreeSnapshot before = bed.Folder();

        DlssRestoreOutcome outcome = await bed.RestoreAsync(RuntimeFamily.FrameGeneration);

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Nothing, "No runtime of this game was updated here, so there is no original to put back."), outcome.Refusal);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_running_game_is_refused()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        _ = bed.Service.Fakes.Processes.Run(bed.PathOf("Game.exe"));
        TreeSnapshot before = bed.Folder();

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Running, "Game.exe is running from this game's folder. Close it first."), outcome.Refusal);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_refused_change_rolls_the_restore_back_whole()
    {
        using UpdateBed bed = new(testContext, At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlssg.dll", "3.5.0"));
        _ = await bed.UpdatedAsync();
        TreeSnapshot before = bed.Folder();

        DlssRestoreOutcome outcome = await bed.DeniedAsync("B", denied => denied.RestoreAsync());

        StringAssert.Contains(outcome.Refusal?.Text, "Nothing was changed", StringComparison.Ordinal);
        Assert.IsEmpty(outcome.Restored);
        before.AssertSame(bed.Folder(), RecordNames.InstallRecord);
    }

    private static string Backup(UpdateBed bed) => bed.PathOf(Install.LayerDisk.Backup(Dlss));
}
