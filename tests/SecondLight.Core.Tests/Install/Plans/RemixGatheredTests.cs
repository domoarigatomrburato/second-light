using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// The remix plan over what the gather brought: a runtime swap whose download failed stops the install when the swap is
/// needed, the swapped runtime's fork read from the download, and a survey that missed the runtime is a wiring error.
/// </summary>
[TestClass]
public sealed class RemixGatheredTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_needed_swap_whose_download_failed_is_refused_before_anything_is_written()
    {
        using PlanBed bed = RemixBeds.Game(".trex", null).WithRuntimeSwap();
        bed.Files.Fail(ComponentIds.RemixRuntime, "GitHub did not answer");

        InstallCheck check = await bed.CheckGatheredAsync(await bed.PlanAsync(Ct, route: RouteId.Remix), Ct);

        InstallBlocker refused = check.Blockers.Single();
        Assert.AreEqual(BlockerKind.RemixRuntimeNotGathered, refused.Kind);
        Assert.Contains("GitHub did not answer", refused.Text);
    }

    [TestMethod]
    public async Task A_swap_that_replaces_nothing_goes_ahead_without_the_download()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering").WithRuntimeSwap();
        bed.Files.Fail(ComponentIds.RemixRuntime, "GitHub did not answer");

        InstallCheck check = await bed.CheckGatheredAsync(await bed.PlanAsync(Ct, route: RouteId.Remix), Ct);

        Assert.IsEmpty(check.Blockers);
    }

    [TestMethod]
    public async Task The_swapped_runtimes_fork_is_read_from_the_download()
    {
        using PlanBed bed = RemixBeds.Game(".trex", null).WithRuntimeSwap();
        bed.Files.SwappedFlavour = RemixFlavour.Uplift;

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("rtx.neuralUplift.enable = True\n", plan.Text("rtx.conf"));
    }

    [TestMethod]
    public async Task Facts_naming_a_runtime_the_survey_did_not_read_are_a_wiring_error()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering");
        _ = await bed.PlanAsync(Ct, route: RouteId.Native);
        FolderSurvey withoutRuntime = bed.Survey! with { RemixFolder = null };

        _ = Assert.ThrowsExactly<InvalidOperationException>(() => RoutePlans.For(bed.Request(RouteId.Remix), withoutRuntime, bed.Files));
    }
}
