using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install;

/// <summary>The refusals the check after the gather weighs from the versions gathered, through its one entry point.</summary>
[TestClass]
public sealed class GatheredRefusalTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_gathered_versions_are_weighed_through_one_entry_point_by_the_route()
    {
        using RefusalBed bed = new();
        GatheredFiles gathered = new();
        gathered.Version(ComponentIds.Feeder, "v0.12.0");

        Assert.AreEqual(BlockerKind.FeederBuild, GatheredRefusals.For(await OnDirect3D10Async(bed, RouteId.Feeder, Ct), gathered).Single().Kind);
        Assert.IsEmpty(GatheredRefusals.For(await OnDirect3D10Async(bed, RouteId.Native, Ct), gathered));
        Assert.IsEmpty(GatheredRefusals.For(await OnDirect3D10Async(bed, RouteId.Uplift, Ct), gathered));
    }

    // The checks' request for route on a Direct3D 10 game.
    private static Task<RefusalRequest> OnDirect3D10Async(RefusalBed bed, RouteId route, CancellationToken cancellationToken) =>
        bed.RequestAsync(bed.Request(route) with { Facts = RefusalGames.Facts with { Api = GraphicsApi.DX10 } }, cancellationToken);
}
