using SecondLight.Core.Components;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>Where an install through <see cref="RouteInstaller"/> stops short, and that it stops before it changes the folder.</summary>
[TestClass]
public sealed class RouteInstallStopTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_executable_that_cannot_be_read_as_one_stops_the_install_before_the_gather()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = new(testContext);
        await File.WriteAllTextAsync(bed.Tree.PathOf("Game.exe"), "not an executable", Ct);
        Untouched untouched = new(bed, gather);

        RouteInstallOutcome outcome = await bed.InstallAsync(gather, RouteId.Native, Ct);

        Assert.AreEqual(BlockerKind.Unreadable, RouteOutcomes.RefusedAs(outcome), RouteOutcomes.Said(outcome));
        untouched.AssertSame("an install refused before the gather");
    }

    [TestMethod]
    public async Task A_setup_whose_layer_manifest_is_not_one_stops_a_vulkan_game_as_a_changed_layout_before_anything_is_placed()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Vulkan);
        bed.WithLayerFolder();
        using GatherBed gather = RouteInstallStops.BrokenLayerManifest(testContext);
        Untouched untouched = new(bed, gather);

        RouteInstallOutcome outcome = await bed.InstallAsync(gather, RouteId.Bridge, Ct);

        Assert.AreEqual(ComponentFailure.LayoutChanged, RouteOutcomes.GatherFailure(outcome), RouteOutcomes.Said(outcome));
        Assert.Contains("ReShade64.json, but not as a layer manifest", RouteOutcomes.Said(outcome));
        untouched.AssertFolderSame("a gather that failed");
    }

    [TestMethod]
    public async Task A_malformed_release_answer_for_a_required_component_stops_the_install_as_a_failed_gather()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallStops.MalformedBridgeRelease(testContext);
        Untouched untouched = new(bed, gather);

        RouteInstallOutcome outcome = await bed.InstallAsync(gather, RouteId.Bridge, Ct);

        Assert.IsInstanceOfType<ReleaseDataException>((outcome as RouteGatherFailed)?.Failure, RouteOutcomes.Said(outcome));
        untouched.AssertFolderSame("a gather that failed");
    }

    [TestMethod]
    public async Task A_setup_whose_layer_manifest_is_not_one_still_installs_on_a_direct3d_12_game_which_needs_no_layer()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallStops.BrokenLayerManifest(testContext);

        _ = await bed.CommitAsync(gather, RouteId.Bridge, Ct);
    }
}
