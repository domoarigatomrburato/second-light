using System.Text;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.Components.Fetch;
using SecondLight.Core.Tests.Components.Sources;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What the gather fetches for the feeder and the standalone route, each file under the name its plan places it as.</summary>
[TestClass]
public sealed class ShaderRouteGatherTests(TestContext testContext)
{
    [TestMethod]
    public async Task The_feeder_gathers_its_add_on_and_shader_the_headers_and_LumeniteFX_at_its_commit()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Feeder().Headers().Lumenite();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.Feeder);

        Assert.AreEqual(
            $"dlss=310.9.16, dlssd=310.9.16, dlssnr=310.9.16-nvidia, feeder=v2.0.0, lumenite={ComponentsBed.Commit}, renodx=own file, reshade=6.8.0, shader_headers={ComponentsBed.Commit}",
            GatherBedRuns.Versions(files));
        CollectionAssert.AreEqual(FetchFixtures.Addon64, GatherBedRuns.Read(files, "feeder", "dlss5-feed.addon64"));
        CollectionAssert.AreEqual(ShaderRouteSources.Text("DLSS5_Feed.fx"), GatherBedRuns.Read(files, "feeder", "DLSS5_Feed.fx"));
        CollectionAssert.AreEqual(ShaderRouteSources.Text("lumenite_Compute.fxh"), GatherBedRuns.Read(files, "lumenite", "lumenite_Compute.fxh"));
        CollectionAssert.AreEqual(ShaderRouteSources.Text("ReShadeUI.fxh"), GatherBedRuns.Read(files, "shader_headers", "ReShadeUI.fxh"));
    }

    [TestMethod]
    public async Task The_feeders_split_layout_gathers_the_host_too()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Feeder().Headers().Lumenite();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { HelperProcess = true }, RouteId.Feeder);

        CollectionAssert.AreEqual(FetchFixtures.Addon64, GatherBedRuns.Read(files, "feeder", "dlss5-feed-helper.addon64"));
        CollectionAssert.AreEqual(ShaderRouteSources.Host, GatherBedRuns.Read(files, "feeder", "dlss5-feed-host64.exe"));
    }

    [TestMethod]
    public async Task The_standalone_route_gathers_its_files_VORT_with_its_includes_and_frame_generation()
    {
        using GatherBed bed = StandaloneSources();

        GatheredFiles files = await StandaloneAsync(bed);

        Assert.AreEqual(
            $"dlss=310.9.16, dlssd=310.9.16, dlssg=310.9.16, dlssnr=310.9.16-nvidia, reshade=6.8.0, shader_headers={ComponentsBed.Commit}, standalone=v2.2.5, vort={ComponentsBed.Commit}",
            GatherBedRuns.Versions(files));
        CollectionAssert.AreEqual(FetchFixtures.Addon64, GatherBedRuns.Read(files, "standalone", "standalone-dlssnr.addon64"));
        Assert.IsTrue(files.Holds("standalone", "StandaloneBoundary.fx"));
        CollectionAssert.AreEqual(GatherFiles.Dll("mirror dlssg"), GatherBedRuns.Read(files, "dlssg", "nvngx_dlssg.dll"));
        Assert.IsTrue(await GatherBedRuns.HoldsAsync(files, "vort", "vort_Shaders-main/Shaders/Includes/vort_Common.fxh", testContext.CancellationToken));
    }

    [TestMethod]
    public async Task The_standalone_routes_gathered_plan_is_installed_with_VORT_includes_from_its_archive()
    {
        using GatherBed gather = StandaloneSources();
        using PlanBed bed = new();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Standalone, await StandaloneAsync(gather), testContext.CancellationToken));

        Assert.IsTrue(bed.Bed.Holds("reshade-shaders/Shaders/Includes/vort_Motion_UI.fxh", ShaderRouteSources.Text("vort_Motion_UI.fxh")));
        Assert.IsTrue(bed.Bed.Holds("reshade-shaders/Shaders/StandaloneBoundary.fx", ShaderRouteSources.Text("StandaloneBoundary.fx")));
    }

    [TestMethod]
    public async Task Frame_generation_no_source_serves_is_a_skipped_line_and_a_note_not_a_failure()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Standalone().Headers().Vort();

        GatheredFiles files = await StandaloneAsync(bed);

        Assert.IsNotNull(files.Failure("dlssg"));
        Assert.Contains("nvngx_dlssg.dll", string.Join(" | ", files.Skipped));
    }

    [TestMethod]
    public async Task An_old_feeder_build_pins_its_renodx_dlss5_build()
    {
        using GatherBed bed = new GatherBed(testContext).Mirror([.. GatherBed.UsualRows, ("renodx-dlss5-4.55", "renodx-dlss5.addon64", GatherFiles.Dll("Krish's 4.55"))])
            .Feeder("v0.7.0")
            .Headers()
            .Lumenite();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { RenodxFile = null }, RouteId.Feeder);

        Assert.AreEqual("4.55", files.Versions["renodx"]);
    }

    // A gather bed serving the standalone route's every source, frame generation's included.
    private GatherBed StandaloneSources() => new GatherBed(testContext).Mirror([.. GatherBed.UsualRows, ShaderRouteSources.DlssgRow]).Standalone().Headers().Vort();

    // The standalone route gathered on bed.
    private static Task<GatheredFiles> StandaloneAsync(GatherBed bed) => bed.GatherAsync(route: RouteId.Standalone);
}

/// <summary>The feeder's, the standalone add-on's and the branch snapshots' releases a gather bed serves.</summary>
internal static class ShaderRouteSources
{
    /// <summary>The mirror's <c>nvngx_dlssg.dll</c> release.</summary>
    public static (string Tag, string Member, byte[] Data) DlssgRow => ("dlssg-310.9.16", "nvngx_dlssg.dll", GatherFiles.Dll("mirror dlssg"));

    /// <summary>The feeder's host process.</summary>
    public static byte[] Host => GatherFiles.Dll("the feeder's host");

    // The start of a PNG file.
    private static byte[] Png => [0x89, .. "PNG\r\n\u001a\n"u8, 0];

    /// <summary>A shader or header file naming itself.</summary>
    public static byte[] Text(string name) => Encoding.UTF8.GetBytes($"// {name}\n");

    /// <summary>The feeder's release <paramref name="tag"/> is its newest, one zip holding every add-on (32-bit and 64-bit), the host and the shader.</summary>
    public static GatherBed Feeder(this GatherBed bed, string tag = "v2.0.0")
    {
        string repository = ComponentRepositories.Feeder;
        string zip = $"DLSS5-Feeder-{tag.TrimStart('v')}.zip";
        _ = bed.Components.Json(ComponentsBed.ApiList(repository, 15), ReleaseJsonText.List(FeederFixtures.Release(tag, 0, zip)));
        _ = bed.Components.Server.AnswerBytes(
            ComponentsBed.Download(repository, tag, zip),
            GatherFiles.Zip(
                ("DLSS5-Feeder/dlss5-feed.addon64", FetchFixtures.Addon64),
                ("DLSS5-Feeder/dlss5-feed.addon32", FetchFixtures.Addon32),
                ("DLSS5-Feeder/dlss5-feed-helper.addon64", FetchFixtures.Addon64),
                ("DLSS5-Feeder/host64/dlss5-feed-host64.exe", Host),
                ("DLSS5-Feeder/reshade-shaders/Shaders/DLSS5_Feed.fx", Text("DLSS5_Feed.fx"))));
        return bed;
    }

    /// <summary>kibblerz's newest release is <c>v2.2.5</c>, its loose files and its boundary shader.</summary>
    public static GatherBed Standalone(this GatherBed bed) =>
        bed.Latest(
            ComponentRepositories.Standalone,
            "v2.2.5",
            ("standalone-dlssnr.addon64", FetchFixtures.Addon64),
            ("nvngx.dll", GatherFiles.Dll("the add-on's bridge")),
            ("DLSS5_AIO_Feed.fx", Text("DLSS5_AIO_Feed.fx")),
            ("StandaloneBoundary.fx", Text("StandaloneBoundary.fx")));

    /// <summary>ReShade's three headers at the commit the API names as <c>slim</c>'s head.</summary>
    public static GatherBed Headers(this GatherBed bed)
    {
        _ = bed.Components.Fixture(ComponentsBed.HeadersHead, "lumenite-mainline-head.json");
        GitHubRepository repository = ComponentCatalog.Of(ComponentIds.ShaderHeaders).Repository;
        foreach (string header in BranchSnapshots.Headers)
        {
            _ = bed.Components.Server.AnswerBytes(repository.RawFile(ComponentsBed.Commit, "Shaders/" + header).AbsoluteUri, Text(header));
        }

        return bed;
    }

    /// <summary>LumeniteFX's archive at the commit the API names as <c>mainline</c>'s head.</summary>
    public static GatherBed Lumenite(this GatherBed bed) =>
        bed.Snapshot(
            ComponentIds.Lumenite,
            ComponentsBed.LumeniteHead,
            "LumeniteFX-mainline",
            [
                BranchSnapshots.LumeniteKernel, .. BranchSnapshots.LumeniteIncludes.Select(include => "Shaders/include/" + include), "Shaders/lumenite_Other.fx",
                BranchSnapshots.LumeniteTexture,
            ]);

    /// <summary>VORT's archive at the commit the API names as <c>main</c>'s head.</summary>
    public static GatherBed Vort(this GatherBed bed) =>
        bed.Snapshot(
            ComponentIds.Vort,
            ComponentsBed.VortHead,
            "vort_Shaders-main",
            CachedComponents.VortMembers);

    // A branch snapshot's head and its archive: each PNG member a PNG, the others shaders naming themselves.
    private static GatherBed Snapshot(this GatherBed bed, string id, string head, string root, string[] members)
    {
        _ = bed.Components.Fixture(head, "lumenite-mainline-head.json");
        Uri archive = ComponentCatalog.Of(id).Repository.CommitArchive(ComponentsBed.Commit);
        _ = bed.Components.Server.AnswerBytes(
            archive.AbsoluteUri,
            GatherFiles.Zip([.. members.Select(path => (root + "/" + path, path.EndsWith(".png", StringComparison.Ordinal) ? Png : Text(Path.GetFileName(path))))]));
        return bed;
    }
}
