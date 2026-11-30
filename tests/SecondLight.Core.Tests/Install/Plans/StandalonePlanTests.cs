using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The standalone route: kibblerz's add-on and its bridge, its shaders with VORT, frame generation, and its notes.</summary>
[TestClass]
public sealed class StandalonePlanTests(TestContext testContext)
{
    private const string Standalone = "Placing the standalone-dlssnr add-on";
    private const string Shaders = "Placing the shaders";
    private const string Dlssg = "Placing nvngx_dlssg.dll";

    private const string Feed =
        ShaderRouteLines.Headers + ", place reshade-shaders/Shaders/DLSS5_AIO_Feed.fx";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_add_on_its_bridge_its_shaders_VORT_and_frame_generation_go_beside_the_game_with_search_paths_and_no_preset()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.AreEqual("place standalone-dlssnr.addon64, place nvngx.dll", plan.Group(Standalone));
        Assert.AreEqual(Feed + ", place reshade-shaders/Shaders/StandaloneBoundary.fx, " + ShaderRouteLines.Vort, plan.Group(Shaders));
        Assert.AreEqual("place nvngx_dlssg.dll", plan.Group(Dlssg));
        CollectionAssert.AreEqual(CachedComponents.Bytes("standalone", "nvngx.dll"), plan.Placed("nvngx.dll"));
        Assert.AreEqual(
            "[ADDON]\r\nAddonPath=.\\\r\n\r\n[GENERAL]\r\nEffectSearchPaths=.\\reshade-shaders\\Shaders\\**\r\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**\r\nPresetPath=.\\ReShadePreset.ini\r\n",
            plan.Text("ReShade.ini"));
        Assert.DoesNotContain("ReShadePreset.ini", plan.Lines());
        Assert.AreEqual(
            "standalone-dlssnr: turn the game's own DLSS, frame generation and anti-aliasing off. The game's resolution at the monitor's gives DLAA, a lower one DLSS super resolution; F10 compares. "
            + "Leave DLSS5_AIO_Feed and vort_MotionEffects unticked in ReShade: the add-on runs them. Its log is %LOCALAPPDATA%\\RHI\\Logs\\standalone-dlssnr.log"
            + " | the nvngx.dll beside standalone-dlssnr is the add-on's own caller bridge, not a driver file: uninstall removes it",
            plan.Notes());
        Assert.AreEqual("", plan.NamedTwice());
    }

    [TestMethod]
    public async Task A_release_without_the_boundary_shader_places_none()
    {
        using PlanBed bed = new PlanBed().Lacking((ComponentIds.Standalone, "StandaloneBoundary.fx"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.AreEqual(Feed + ", " + ShaderRouteLines.Vort, plan.Group(Shaders));
    }

    [TestMethod]
    public async Task The_games_own_frame_generation_beside_it_is_kept_when_keep_is_on_and_swapped_when_off()
    {
        using PlanBed kept = new(PlanFolders.GameDlssg);
        using PlanBed swapped = new(PlanFolders.GameDlssg) { Settings = RouteSettings.Default with { KeepGameDlss = false } };

        InstallPlan keeping = await kept.PlanAsync(Ct, route: RouteId.Standalone);
        InstallPlan swapping = await swapped.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.IsEmpty(keeping.Group(Dlssg));
        Assert.Contains("nvngx_dlssg.dll: the game's own is kept, as 'keep the game's own' asks", keeping.Header.Skipped);
        Assert.AreEqual("place nvngx_dlssg.dll", swapping.Group(Dlssg));
    }

    [TestMethod]
    [DataRow("NVIDIA GeForce RTX 3070", true)]
    [DataRow("NVIDIA GeForce RTX 4070", false)]
    public async Task Below_RTX_40_a_note_says_the_add_on_falls_back_to_real_frames(string card, bool said)
    {
        using PlanBed bed = new();
        bed.Facts = bed.Facts with { Gpu = RouteFactsBeds.Card(0x10DE, card) };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.AreEqual(said, plan.Notes().Contains("on this one the add-on falls back to real frames", StringComparison.Ordinal));
        Assert.AreEqual("place nvngx_dlssg.dll", plan.Group(Dlssg));
    }

    [TestMethod]
    public async Task Frame_generation_that_failed_to_download_is_left_out_with_a_note()
    {
        using PlanBed bed = new();
        bed.Files.Fail(ComponentIds.Dlssg, "HTTP 503");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.IsEmpty(plan.Group(Dlssg));
        Assert.Contains("nvngx_dlssg.dll could not be downloaded (HTTP 503): frame generation stays off", plan.Notes());
    }

    [TestMethod]
    public async Task Frame_generation_that_failed_to_download_keeps_the_one_the_previous_install_placed()
    {
        using PlanBed bed = new();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Standalone, Ct));
        bed.Files.Fail(ComponentIds.Dlssg, "HTTP 503");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Standalone);

        Assert.AreEqual("keep nvngx_dlssg.dll", plan.Group(Dlssg));
        Assert.Contains("nvngx_dlssg.dll could not be downloaded (HTTP 503): the one the previous install placed stays", plan.Notes());
        Assert.AreEqual("1.0", plan.Header.Components["dlssg"]);
    }
}
