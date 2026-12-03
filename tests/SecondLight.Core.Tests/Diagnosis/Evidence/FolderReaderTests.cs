using SecondLight.Core.Diagnosis.Evidence;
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

        Assert.AreEqual(new FolderEvidence(RecordAnswer.None, null, false, null, [], [], null) with { Files = evidence.Files, Markers = evidence.Markers }, evidence);
        Assert.IsEmpty(evidence.Files);
        Assert.IsEmpty(evidence.Markers);
    }

    [TestMethod]
    public async Task An_installed_record_lists_its_files_present_or_gone()
    {
        using FolderBed bed = Feeder();

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(RecordAnswer.Installed, evidence.Answer);
        Assert.IsTrue(evidence.HoldsDlss5);
        CollectionAssert.AreEqual((bool[])[true, false], evidence.Files.Select(file => file.Present).ToArray());
        Assert.AreEqual("reshade-shaders/Shaders/DLSS5_Feed.fx", evidence.Files[1].Entry.Path);
    }

    [TestMethod]
    public async Task The_note_is_read_from_the_state_beside_the_markers_and_the_route_off_the_files()
    {
        using FolderBed bed = Feeder().KeepNote();

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(FolderBed.Note, evidence.FailureNote);
        CollectionAssert.AreEqual((string[])["dlss5-feed.addon64"], evidence.Markers.ToArray());
        Assert.AreEqual(RouteId.Feeder, evidence.RouteOffFiles);
    }

    [TestMethod]
    public async Task A_record_of_the_dlss_update_alone_holds_no_dlss5_install()
    {
        using FolderBed bed = new FolderBed().Record(update: true, Recorded.Ours("nvngx_dlss.dll"));

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(RecordAnswer.Installed, evidence.Answer);
        Assert.IsFalse(evidence.HoldsDlss5);
    }

    [TestMethod]
    public async Task A_damaged_record_is_unreadable_with_its_reason()
    {
        using var bed = new FolderBed(TreeFile.Text(RecordNames.InstallRecord, "{ not json"));

        FolderEvidence evidence = (await bed.ReadAsync(TestContext.CancellationToken)).Evidence!;

        Assert.AreEqual(RecordAnswer.Unreadable, evidence.Answer);
        Assert.AreEqual(RecordProblem.Damaged, evidence.Recorded!.Problem);
        Assert.IsEmpty(evidence.Files);
    }

    [TestMethod]
    [DataRow(InstallState.Installing, nameof(RecordAnswer.Installing))]
    [DataRow(InstallState.Removing, nameof(RecordAnswer.Removing))]
    public void Each_state_of_the_record_is_its_answer(InstallState state, string answer) =>
        Assert.AreEqual(Enum.Parse<RecordAnswer>(answer), FolderReader.Answer(new RecordedInstall(state, [])));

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

    private sealed class ThrowingRecords : IInstallRecords
    {
        public Task<RecordedInstall?> FindAsync(string folder, CancellationToken cancellationToken) => throw new IOException("held");
    }
}
