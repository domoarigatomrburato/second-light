using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A folder's evidence: the record through install's reader, the failure note and the recorded files.</summary>
[TestClass]
public sealed class FolderReaderTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task A_folder_with_no_record_and_nothing_of_ours_says_so()
    {
        using var bed = new FolderBed(TreeFile.Text("Game.exe", "game"));

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.IsNull(evidence.Recorded);
        Assert.IsFalse(evidence.HoldsDlss5);
        Assert.IsNull(evidence.FailureNote);
        Assert.IsNull(evidence.RouteOffFiles);
        Assert.IsNull(evidence.RemixRuntime);
        Assert.IsEmpty(evidence.Files);
        Assert.IsEmpty(evidence.Markers);
        Assert.IsTrue(evidence.Listed);
    }

    [TestMethod]
    public async Task An_installed_record_lists_its_files_present_or_gone()
    {
        using FolderBed bed = Feeder();

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.IsTrue(evidence.HoldsDlss5);
        CollectionAssert.AreEqual((FilePresence[])[FilePresence.Present, FilePresence.Absent], evidence.Files.Select(file => file.Presence).ToArray());
        Assert.AreEqual("reshade-shaders/Shaders/DLSS5_Feed.fx", evidence.Files[1].Entry.Path);
    }

    [TestMethod]
    public async Task A_recorded_file_whose_presence_cannot_be_checked_is_never_gone()
    {
        using FolderBed bed = Held();

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        // Unknown where the drive refuses to say; on Windows, whose deny leaves a file's attributes readable, there.
        Assert.AreNotEqual(FilePresence.Absent, evidence.Files.Single().Presence);
    }

    [TestMethod]
    public async Task A_folder_that_cannot_be_listed_says_its_markers_and_route_are_not_known()
    {
        using var bed = new FolderBed(TreeFile.Text("dlss5-feed.addon64", "add-on"));
        Access.Deny(bed.Game.Root);

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.IsFalse(evidence.Listed);
        Assert.IsEmpty(evidence.Markers);
        Assert.IsNull(evidence.RouteOffFiles);
    }

    [TestMethod]
    public async Task The_note_is_read_from_the_state_beside_the_markers_and_the_route_off_the_files()
    {
        using FolderBed bed = Feeder().KeepNote();

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(FolderBed.Note, evidence.FailureNote);
        Assert.AreEqual(InstallState.Installed, evidence.Recorded?.State);
        CollectionAssert.AreEqual((string[])["dlss5-feed.addon64"], evidence.Markers.ToArray());
        Assert.AreEqual(RouteId.Feeder, evidence.RouteOffFiles);
    }

    [TestMethod]
    public async Task A_record_of_the_dlss_update_alone_holds_no_dlss5_install()
    {
        using FolderBed bed = new FolderBed().Record(update: true, Recorded.Ours("nvngx_dlss.dll"));

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(InstallState.Installed, evidence.Recorded?.State);
        Assert.IsFalse(evidence.HoldsDlss5);
    }

    [TestMethod]
    public async Task A_damaged_record_is_unreadable_with_its_reason()
    {
        using var bed = new FolderBed(TreeFile.Text(RecordNames.InstallRecord, "{ not json"));

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(InstallState.Unreadable, evidence.Recorded?.State);
        Assert.AreEqual(RecordProblem.Damaged, evidence.Recorded!.Problem);
        Assert.IsEmpty(evidence.Files);
    }

    [TestMethod]
    public async Task A_reader_that_throws_is_a_reader_failure()
    {
        using var bed = new FolderBed();

        EvidenceReading<FolderEvidence> reading = await bed.ReadAsync(TestContext.CancellationToken, new ThrowingRecords());

        Assert.IsInstanceOfType<IOException>(reading.Failure);
        Assert.IsNull(reading.Evidence);
    }

    // A feeder install whose shader is gone.
    private static FolderBed Feeder() =>
        new FolderBed(TreeFile.Text("dlss5-feed.addon64", "add-on")).Record(update: false, Recorded.Ours("dlss5-feed.addon64"), Recorded.Ours("reshade-shaders/Shaders/DLSS5_Feed.fx"));

    // A feeder install whose add-on lies in a folder that refuses every access.
    private static FolderBed Held()
    {
        FolderBed bed = new FolderBed(TreeFile.Text("held/dlss5-feed.addon64", "add-on")).Record(update: false, Recorded.Ours("held/dlss5-feed.addon64"));
        Access.Deny(bed.Game.PathOf("held"));
        return bed;
    }

    private sealed class ThrowingRecords : IInstallRecords
    {
        public Task<RecordedInstall?> FindAsync(string folder, CancellationToken cancellationToken) => throw new IOException("held");
    }
}
