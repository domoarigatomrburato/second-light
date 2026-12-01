using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The checks an install through <see cref="RouteInstaller"/> refuses at, and that they refuse before the folder changes.</summary>
[TestClass]
public sealed class RouteInstallRefusalTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_missing_install_folder_is_refused_as_missing_not_as_a_file_that_cannot_be_read()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallBeds.Lean(new GatherBed(testContext));
        Untouched untouched = new(bed, gather);

        RouteInstallOutcome outcome = await bed.InstallFromAsync(gather, RouteId.Native, "Gone/Game.exe", Ct);

        Assert.AreEqual(BlockerKind.FolderMissing, RouteOutcomes.RefusedAs(outcome), RouteOutcomes.Said(outcome));
        untouched.AssertSame("an install refused before the gather");
    }

    [TestMethod]
    public async Task A_drive_with_room_for_the_preview_and_not_for_the_gathered_files_is_refused_after_the_gather_before_anything_is_placed()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallBeds.Lean(new GatherBed(testContext));
        await bed.LeaveRoomForThePreviewAsync(gather, RouteId.Native, Ct);
        Untouched untouched = new(bed, gather);

        RouteInstallOutcome outcome = await bed.InstallAsync(gather, RouteId.Native, Ct);

        Assert.AreEqual("FreeSpace", RouteOutcomes.GatheredRefusal(outcome)?.Kinds(), RouteOutcomes.Said(outcome));
        untouched.AssertFolderSame("a check after the gather that refused");
    }

    [TestMethod]
    public async Task A_protected_game_is_refused_with_the_libraries_verdict_before_its_executable_is_read()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = new(testContext);
        await File.WriteAllTextAsync(bed.Tree.PathOf("Game.exe"), "not an executable", Ct);
        Untouched untouched = new(bed, gather);

        string[] said = await bed.PreviewThenInstallProtectedAsync(gather, RouteId.Native, Ct);

        CollectionAssert.AreEqual(new[] { RouteInstallTwists.ProtectedVerdict, RouteInstallTwists.ProtectedVerdict }, said);
        untouched.AssertSame("an install the library's verdict refused");
    }

    [TestMethod]
    public async Task A_record_that_turns_unreadable_during_the_downloads_is_refused_after_the_gather_before_anything_is_placed()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallBeds.Lean(new GatherBed(testContext));
        TreeSnapshot before = bed.Bed.Snapshot();

        RouteInstallOutcome outcome = await bed.InstallBreakingTheRecordAsync(gather, RouteId.Native, Ct);

        Assert.AreEqual("Record", RouteOutcomes.GatheredRefusal(outcome)?.Kinds(), RouteOutcomes.Said(outcome));
        Assert.AreEqual("second-light.json", bed.AddedSince(before));
    }
}
