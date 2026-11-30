using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>routes.md, "What the person can override": a route that is not offered for the game, or cannot work for it, cannot be chosen.</summary>
[TestClass]
public sealed class RouteOfferTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_route_the_game_is_not_offered_is_refused_before_anything_is_written_naming_it()
    {
        using PlanBed bed = new() { Offer = RefusalGames.Offer(RefusalGames.Option(RouteId.Native), RefusalGames.Option(RouteId.Bridge)) };

        string refused = await bed.RefusedAsync(await bed.PlanAsync(Ct, route: RouteId.Upstream), Ct);

        Assert.AreEqual(
            "RouteNotOffered: The neural-upstream route is not offered for this game, so it cannot be chosen. Choose one of the routes the game's page lists, then install again.",
            refused);
    }

    [TestMethod]
    public async Task An_offered_route_that_cannot_work_is_refused_with_the_dropdowns_own_note()
    {
        RouteOption upstream = new(RouteId.Upstream, false, [new("RouteFitUpstreamNeedsDlss", [])], RouteReliability.Beta, []);
        using PlanBed bed = new() { Offer = RefusalGames.Offer(RefusalGames.Option(RouteId.Native), upstream) };

        string refused = await bed.RefusedAsync(await bed.PlanAsync(Ct, route: RouteId.Upstream), Ct);

        Assert.AreEqual(
            "RouteNotOffered: The neural-upstream route cannot work for this game: the game must already use DLSS. Choose another of the routes the game's page lists, then install again.",
            refused);
    }

    [TestMethod]
    public async Task An_offered_usable_route_passes_with_its_warnings()
    {
        using PlanBed bed = new() { Offer = RefusalGames.Offer(RefusalGames.Option(RouteId.Native), RefusalGames.Option(RouteId.Bridge, RouteReliability.Beta)) };
        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        InstallCheck check = await bed.CheckAsync(plan, Ct);

        check.AssertAllowed();
        Assert.StartsWith("bridge is beta on this game", check.Warnings.Single());
    }

    [TestMethod]
    public async Task A_route_not_offered_gives_no_route_warnings_only_its_refusal()
    {
        using PlanBed bed = new() { Offer = RefusalGames.Offer(RefusalGames.Option(RouteId.Native, RouteReliability.Beta)) };

        InstallCheck check = await bed.CheckAsync(await bed.PlanAsync(Ct, route: RouteId.Renodx), Ct);

        Assert.AreEqual("RouteNotOffered", check.Kinds());
        Assert.IsEmpty(check.Warnings);
    }

    [TestMethod]
    public async Task A_game_no_route_can_serve_is_refused_for_itself_alone_not_for_an_empty_dropdown()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.Unknown);
        bed.Offer = RefusalGames.Offer();

        InstallCheck check = await bed.CheckAsync(await bed.PlanAsync(Ct), Ct);

        Assert.AreEqual("Api", check.Kinds());
    }
}
