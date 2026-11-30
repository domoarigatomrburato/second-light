using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The remix refusals over the route plans, each before anything is written, and the route's reliability with the swap.</summary>
[TestClass]
public sealed class RemixPlanRefusalTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task No_runtime_is_refused_before_anything_is_written()
    {
        using PlanBed bed = new();

        Assert.Contains(nameof(BlockerKind.NoRemixRuntime), await bed.RefusedWritingNothingAsync(RouteId.Remix, Ct));
    }

    [TestMethod]
    public async Task A_runtime_without_the_pass_and_no_swap_is_refused_before_anything_is_written()
    {
        using PlanBed bed = RemixBeds.Game(".trex", null);

        Assert.Contains(nameof(BlockerKind.RemixWithoutNeuralPass), await bed.RefusedWritingNothingAsync(RouteId.Remix, Ct));
    }

    [TestMethod]
    public async Task A_Remix_game_refuses_another_route_before_anything_is_written()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering");

        Assert.Contains(nameof(BlockerKind.RemixOnly), await bed.RefusedWritingNothingAsync(RouteId.Native, Ct));
    }

    [TestMethod]
    public async Task An_unreadable_runtime_is_refused_with_the_swap_on_too()
    {
        using PlanBed bed = RemixBeds.Game(".trex", null).WithRuntimeSwap();
        using FileStream held = bed.Refusal.Lock(".trex/d3d9.dll");
        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.Contains(nameof(BlockerKind.RemixRuntimeUnreadable), await bed.RefusedAsync(plan, Ct));
    }

    [TestMethod]
    public async Task The_preview_says_the_one_rtx_conf_line_and_nothing_else_in_the_file()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering", RemixBeds.Conf("rtx.conf"));

        InstallCheck check = await bed.CheckAsync(await bed.PlanAsync(Ct, route: RouteId.Remix), Ct);

        Assert.Contains(
            $"outside: rtx.conf ({GameFolders.RtxNeuralKey} = True - this one line, nothing else in the file is touched)",
            string.Join("\n", InstallPreview.Of(check).Lines()));
    }

    [TestMethod]
    public async Task With_the_swap_the_reliability_line_says_experimental()
    {
        using PlanBed bed = RemixBeds.Game(".trex", null).WithRuntimeSwap();
        bed.Offer = RefusalGames.Offer(RouteId.Remix, RouteReliability.Beta);

        InstallCheck check = await bed.CheckAsync(await bed.PlanAsync(Ct, route: RouteId.Remix), Ct);

        Assert.Contains("remix is experimental on this game", string.Join(" | ", check.Warnings));
        Assert.DoesNotContain("remix is beta", string.Join(" | ", check.Warnings));
    }
}
