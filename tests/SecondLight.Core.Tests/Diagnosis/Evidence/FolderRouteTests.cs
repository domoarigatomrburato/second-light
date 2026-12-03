using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The route read off a folder's files when its record is gone, most exclusive marker first, and our marker files.</summary>
[TestClass]
public sealed class FolderRouteTests
{
    [TestMethod]
    [DataRow("OptiScaler.log", RouteId.OptiScaler)]
    [DataRow("dlss5-bridge.addon64", RouteId.Bridge)]
    [DataRow("nvngx.dll.addon64", RouteId.Upstream)]
    [DataRow("dlss5-feed.log", RouteId.Feeder)]
    [DataRow("dlss5-feed-helper.addon64", RouteId.Feeder)]
    [DataRow("standalone-dlssnr.addon64", RouteId.Standalone)]
    [DataRow("gitc-uplift.addon32", RouteId.Uplift)]
    [DataRow("renodx-dlss.addon64", RouteId.Renodx)]
    [DataRow("renodx-dlss5.addon64", RouteId.Native)]
    public void A_route_s_own_file_says_the_route(string file, RouteId route)
    {
        using var tree = GameTree.Of(TreeFile.Text(file, "ours"));

        Assert.AreEqual(route, Of(tree.Root).RouteOffFiles);
    }

    [TestMethod]
    public void The_more_exclusive_marker_wins()
    {
        // The feeder and the bridge put renodx-dlss5.addon64 down too; OptiScaler's files win over every add-on.
        using var bridge = GameTree.Of(TreeFile.Text("renodx-dlss5.addon64", "x"), TreeFile.Text("dlss5-bridge.addon64", "x"));
        using var opti = GameTree.Of(TreeFile.Text("OptiScaler.ini", "x"), TreeFile.Text("dlss5-bridge.addon64", "x"), TreeFile.Text("bin/.trex/d3d9.dll", "x"));

        Assert.AreEqual(RouteId.Bridge, Of(bridge.Root).RouteOffFiles);
        Assert.AreEqual(RouteId.OptiScaler, Of(opti.Root).RouteOffFiles);
    }

    [TestMethod]
    public void A_remix_runtime_says_remix_and_our_model_inside_it_is_a_marker()
    {
        using var tree = GameTree.Of(TreeFile.Text(".trex/d3d9.dll", "runtime"), TreeFile.Text(".trex/nvngx_dlssnr.dll", "ours"), TreeFile.Text("dlss5-feed.log", "x"));

        FolderEvidence evidence = Of(tree.Root);

        Assert.AreEqual(RouteId.Remix, evidence.RouteOffFiles);
        Assert.AreEqual(Path.Join(tree.Root, ".trex"), evidence.RemixRuntime);
        CollectionAssert.AreEqual((string[])["dlss5-feed.log", Path.Join(".trex", "nvngx_dlssnr.dll")], evidence.Markers.ToArray());
    }

    [TestMethod]
    public void A_remix_runtime_without_our_model_is_no_marker()
    {
        using var tree = GameTree.Of(TreeFile.Text(".trex/d3d9.dll", "the mod's runtime"));

        Assert.IsEmpty(Of(tree.Root).Markers);
    }

    private static FolderEvidence Of(string folder) => FolderReader.Of(folder, null, null, new SharedListings(), CancellationToken.None);
}
