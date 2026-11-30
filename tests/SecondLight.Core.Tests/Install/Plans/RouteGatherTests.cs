using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components.Fetch;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What the gather fetches for upstream, bridge, renodx, DXVK and REFramework, each file under the name its plan places it as.</summary>
[TestClass]
public sealed class RouteGatherTests(TestContext testContext)
{
    private const string ShortFuseNewest = "renodx-dlss-SF-310.8.SF-v2";
    private const string ShortFuseOlder = "renodx-dlss-SF-310.7.SF";

    [TestMethod]
    public async Task Upstream_gathers_its_add_on_and_no_nvngx_dlss()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Upstream();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.Upstream);

        Assert.AreEqual("dlssd=310.9.16, dlssnr=310.9.16-nvidia, reshade=6.8.0, upstream=v1.1", GatherBedRuns.Versions(files));
        Assert.AreEqual(FileFacts.Of(FetchFixtures.Addon64), files.Of("upstream", "nvngx.dll.addon64").Facts);
    }

    [TestMethod]
    public async Task The_bridge_gathers_its_add_on_under_the_name_it_is_placed_as_whatever_its_release_calls_it()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Bridge("dlss5-bridge-2.0.0.addon64");

        GatheredFiles files = await bed.GatherAsync(route: RouteId.Bridge);

        Assert.AreEqual("bridge=v2.0.0, dlss=310.9.16, dlssd=310.9.16, dlssnr=310.9.16-nvidia, renodx=own file, reshade=6.8.0", GatherBedRuns.Versions(files));
        Assert.AreEqual(FileFacts.Of(FetchFixtures.Addon64), files.Of("bridge", "dlss5-bridge.addon64").Facts);
    }

    [TestMethod]
    public async Task DXVK_is_gathered_with_both_architectures_files()
    {
        using GatherBed bed = new(testContext);
        _ = bed.UsualMirror().Dxvk();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { Dxvk = true }, facts: GatherFiles.Rtx50Game with { Api = GraphicsApi.DX11 });

        Assert.AreEqual("v2.7", files.Versions["dxvk"]);
        CollectionAssert.AreEqual(GameFolders.Dll("dxvk x32/d3d8.dll"), GatherBedRuns.Read(files, "dxvk", "x32/d3d8.dll"));
        CollectionAssert.AreEqual(GameFolders.Dll("dxvk x64/dxgi.dll"), GatherBedRuns.Read(files, "dxvk", "x64/dxgi.dll"));
    }

    [TestMethod]
    public async Task Each_gathered_component_offers_its_files_for_a_pattern_and_one_never_gathered_is_an_error()
    {
        using GatherBed bed = new(testContext);
        _ = bed.UsualMirror().Dxvk();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { Dxvk = true }, facts: GatherFiles.Rtx50Game with { Api = GraphicsApi.DX11 });

        Assert.IsTrue(await HoldsAsync(files, "dxvk", "x64/dxgi.dll"));
        Assert.IsTrue(await HoldsAsync(files, "reshade", ".dll"));
        _ = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => HoldsAsync(files, "never-gathered", ".dll"));
    }

    // Whether component id's package holds a file whose path ends in ending, there in the cache.
    private async Task<bool> HoldsAsync(GatheredFiles files, string id, string ending) =>
        (await files.MembersAsync(id, testContext.CancellationToken))!.Any(member => member.Path.EndsWith(ending, StringComparison.Ordinal) && File.Exists(member.Cached));

    [TestMethod]
    public async Task REFramework_is_gathered_for_an_RE_Engine_game()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Reframework();

        GatheredFiles files = await bed.GatherAsync(facts: GatherFiles.Rtx50Game with { IsReEngine = true });

        Assert.AreEqual("nightly-01", files.Versions["reframework"]);
        CollectionAssert.AreEqual(GatherFiles.Dll("REFramework"), GatherBedRuns.Read(files, "reframework", "dinput8.dll"));
    }

    [TestMethod]
    public async Task Renodx_takes_ShortFuses_newest_build_and_Krishs_not_at_all()
    {
        using GatherBed bed = ShortFuseBed();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.Renodx);

        Assert.AreEqual("310.8.SF-v2", files.Versions["renodx_sf"]);
        Assert.IsFalse(files.Versions.ContainsKey("renodx"));
        CollectionAssert.AreEqual(GatherFiles.Dll("SF new"), GatherBedRuns.Read(files, "renodx_sf", "renodx-dlss.addon64"));
    }

    [TestMethod]
    public async Task A_renodx_dlss5_build_or_file_chosen_for_another_route_is_not_read_on_renodx()
    {
        using GatherBed bed = ShortFuseBed();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { RenodxLabel = "310.7.SF" }, RouteId.Renodx);

        Assert.AreEqual("310.8.SF-v2", files.Versions["renodx_sf"]);
        Assert.AreNotEqual(bed.OwnAddon, GatherBedRuns.PathOf(files, "renodx_sf", "renodx-dlss.addon64"));
        Assert.DoesNotContain("not on the build list", string.Join(" | ", files.Notes));
    }

    [TestMethod]
    public async Task A_route_whose_gather_is_not_written_yet_is_refused_before_anything_is_asked()
    {
        using GatherBed bed = new(testContext);

        NotSupportedException refused = await Assert.ThrowsExactlyAsync<NotSupportedException>(() => bed.GatherAsync(route: RouteId.Feeder));

        Assert.Contains("is not written yet", refused.Message);
        Assert.IsEmpty(bed.Components.Server.Requests);
    }

    // The usual mirror with ShortFuse's two builds and Krish's one.
    private GatherBed ShortFuseBed() => new GatherBed(testContext).Mirror(
        [
            .. GatherBed.UsualRows,
            (ShortFuseNewest, KnownFiles.ShortFuseAddon, GatherFiles.Dll("SF new")),
            (ShortFuseOlder, KnownFiles.ShortFuseAddon, GatherFiles.Dll("SF old")),
            ("renodx-dlss5-4.55", KnownFiles.RenodxAddon, GatherFiles.Dll("Krish's")),
        ]);
}
