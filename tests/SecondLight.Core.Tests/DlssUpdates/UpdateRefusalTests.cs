using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Graphics;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;
using static SecondLight.Core.Tests.DlssUpdates.UpdateGameTests;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>What an update of one game refuses or skips, and why, through the games service; and the families it is limited to.</summary>
[TestClass]
public sealed class UpdateRefusalTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_game_with_no_runtime_has_nothing_to_update()
    {
        using UpdateBed bed = new(testContext);

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Nothing, "No 64-bit DLSS runtime of this game was found to update."), outcome.Refusal);
    }

    [TestMethod]
    public async Task The_families_asked_are_the_only_ones_updated()
    {
        using UpdateBed bed = new(testContext, Alpha);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync(RuntimeFamily.FrameGeneration);

        Assert.AreEqual($"FrameGeneration {AlphaDlssg} 3.5.0 -> 310.5.2 backed up", outcome.Replaced());
        Assert.AreEqual("3.7.20", await bed.VersionAsync(AlphaDlss));
    }

    [TestMethod]
    public async Task A_runtime_with_no_build_from_NVIDIA_is_skipped_with_its_reason()
    {
        using UpdateBed bed = new(testContext, Alpha);
        _ = bed.Nvidia.Serve(KnownFiles.FrameGeneration, Runtime("310.5.2")[..1000]);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual($"{AlphaDlssg} NVIDIA publishes no build of it", outcome.Skipped());
        Assert.AreEqual($"SuperResolution {AlphaDlss} 3.7.20 -> 310.4.0 backed up", outcome.Replaced());
    }

    [TestMethod]
    public async Task A_runtime_with_no_readable_version_is_skipped_never_offered()
    {
        using UpdateBed bed = new(testContext, Unversioned("nvngx_dlss.dll"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.Nothing, outcome.Refusal?.Kind);
        Assert.AreEqual("nvngx_dlss.dll its version cannot be read", outcome.Skipped());
    }

    [TestMethod]
    public async Task A_read_only_install_folder_is_refused_in_installs_words()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        FakeFolderAccess access = new FakeFolderAccess().Deny(bed.Root);

        DlssUpdateOutcome outcome = await bed.UpdateWithAsync(access: access);

        Assert.AreEqual(DlssRefusalKind.ReadOnly, outcome.Refusal?.Kind);
        StringAssert.StartsWith(outcome.Refusal!.Text, "No permission to write into", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_damaged_record_is_refused_in_installs_words()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), TreeFile.Text(RecordNames.InstallRecord, "{ damaged"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.Record, outcome.Refusal?.Kind);
        StringAssert.StartsWith(outcome.Refusal!.Text, "This folder's install record is damaged", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_drive_without_room_for_the_new_files_is_refused_in_installs_words()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.UpdateWithAsync(space: FakeFreeSpace.OneDrive);

        Assert.AreEqual(DlssRefusalKind.Space, outcome.Refusal?.Kind);
        StringAssert.StartsWith(outcome.Refusal!.Text, "Not enough space on G:", StringComparison.Ordinal);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_record_an_install_left_open_is_finished_first()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss: true, testContext.CancellationToken);
        await UpdateStacks.ReopenAsync(bed, testContext.CancellationToken);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll 3.7.20 -> 310.4.0 backed up", outcome.Replaced());
    }
}
