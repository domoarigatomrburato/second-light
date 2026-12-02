using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Records;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>Each row of "What happens to each file" (dlss-updates.md) past the game's own, after an update of <c>nvngx_dlss.dll</c> 3.7.20.</summary>
[TestClass]
public sealed class UpdateRowTests(TestContext testContext)
{
    [TestMethod]
    public async Task The_file_as_written_gets_the_newer_build_and_the_backup_stays()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        _ = bed.Nvidia.Published("v310.9.16", "310.6.0", NewDlssg, NewDlssd);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 310.4.0 -> 310.6.0", outcome.Replaced());
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Install.LayerDisk.Backup(Dlss)));
    }

    [TestMethod]
    public async Task The_games_original_again_gets_the_new_build_and_the_backup_stays()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.7.20"), testContext.CancellationToken);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 3.7.20 -> 310.4.0", outcome.Replaced());
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Install.LayerDisk.Backup(Dlss)));
    }

    [TestMethod]
    public async Task Another_file_is_backed_up_as_the_games_own_and_the_old_backup_superseded_and_named()
    {
        using UpdateBed bed = await UpdateJobs.UpdatedBedAsync(testContext, At(Dlss, "3.7.20"));
        await File.WriteAllBytesAsync(bed.PathOf(Dlss), Dll("3.8.10"), testContext.CancellationToken);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 3.8.10 -> 310.4.0 backed up", outcome.Replaced());
        Assert.AreEqual("3.8.10", await bed.VersionAsync(Install.LayerDisk.Backup(Dlss)));
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss + RecordNames.SupersededSuffix));
        Assert.IsTrue(outcome.Notes.Any(note => note.Contains(Dlss + RecordNames.SupersededSuffix, StringComparison.Ordinal)), string.Join("|", outcome.Notes));
    }

    [TestMethod]
    public async Task A_file_under_the_backup_name_the_record_does_not_list_is_not_trusted_and_goes_at_commit()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At(Install.LayerDisk.Backup(Dlss), "1.0.0"));

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 3.7.20 -> 310.4.0 backed up", outcome.Replaced());
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Install.LayerDisk.Backup(Dlss)));
        Assert.DoesNotContain("1.0.0", await VersionsAsync(bed));
    }

    [TestMethod]
    public async Task An_entry_whose_file_and_backup_are_both_gone_is_dropped_with_its_line()
    {
        using UpdateBed bed = new(testContext, At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("A/nvngx_dlss.dll"));
        File.Delete(bed.PathOf("A/nvngx_dlss.dll" + RecordNames.BackupSuffix));
        _ = bed.Nvidia.Published("v310.9.16", "310.6.0", NewDlssg, NewDlssd);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution B/nvngx_dlss.dll 310.4.0 -> 310.6.0", outcome.Replaced());
        Assert.IsEmpty(outcome.Skipped);
        Assert.Contains("A/nvngx_dlss.dll and its backup are both gone. Verify the game's files in its launcher to get it back.", outcome.Notes);
        Assert.AreEqual("B/nvngx_dlss.dll update", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task A_dropped_entry_is_no_note_when_the_update_rolls_back()
    {
        using UpdateBed bed = new(testContext, At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("A/nvngx_dlss.dll"));
        File.Delete(bed.PathOf("A/nvngx_dlss.dll" + RecordNames.BackupSuffix));
        _ = bed.Nvidia.Published("v310.9.16", "310.6.0", NewDlssg, NewDlssd);

        DlssUpdateOutcome outcome = await bed.DeniedAsync("B", denied => denied.UpdateAsync());

        Assert.IsNotNull(outcome.Refusal);
        Assert.IsEmpty(outcome.Notes);
        Assert.AreEqual("A/nvngx_dlss.dll update|B/nvngx_dlss.dll update", await bed.LayersAsync());
    }

    // The versions of every file in the game folder.
    private static async Task<IReadOnlyList<string?>> VersionsAsync(UpdateBed bed)
    {
        List<string?> versions = [];
        foreach (string path in bed.Folder().Paths)
        {
            versions.Add(await bed.VersionAsync(path));
        }

        return versions;
    }
}
