using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The feeder route: its add-on per layout, the host in <c>host64\</c>, the shaders and the provider's, and its settings files.</summary>
[TestClass]
public sealed class FeederPlanTests(TestContext testContext)
{
    private const string Feeder = "Placing the feeder and renodx-dlss5 add-ons";
    private const string Host = "Placing the feeder's host process and its ReShade in host64";
    private const string Shaders = "Placing the shaders";
    private const string Configs = "Writing ReShadePreset.ini and dlss5-feed.cfg";

    private const string Headers =
        ShaderRouteLines.Headers + ", place reshade-shaders/Shaders/DLSS5_Feed.fx";

    private const string Lumenite =
        "place reshade-shaders/Shaders/lumenite_Kernel.fx, place reshade-shaders/Shaders/include/lumenite_Projections.fxh, place reshade-shaders/Shaders/include/lumenite_Helpers.fxh, "
        + "place reshade-shaders/Shaders/include/lumenite_Compute.fxh, place reshade-shaders/Shaders/include/lumenite_ColorManagement.fxh, place reshade-shaders/Textures/lumenite_bluenoise256.png";

    private const string SearchPaths =
        "[GENERAL]\r\nEffectSearchPaths=.\\reshade-shaders\\Shaders\\**\r\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**\r\nPresetPath=.\\ReShadePreset.ini\r\n";

    private const string Defaults =
        "enabled=1\nmode=2\nhdr=-1\ndepth_inverted=-1\nflags=-1\nreset_every=0\nwarmup_rebuild=180\nrebuild=0\nlog_frames=3\ncreate_delay=60\npreset=0\nwork_resolution=100\nmv_scale_x=1.0\nmv_scale_y=1.0\n";

    private const string SmoothMotion = "in the game: switch NVIDIA Smooth Motion off, and the game's own MSAA (DLAA replaces it, and under MSAA ReShade cannot read every depth buffer); the feeder always runs DLAA and ignores the game's own DLSS";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_64_bit_game_gets_the_add_on_beside_it_LumeniteFX_and_the_settings_files()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place dlss5-feed.addon64, place renodx-dlss5.addon64", plan.Group(Feeder));
        Assert.AreEqual(Headers + ", " + Lumenite, plan.Group(Shaders));
        Assert.AreEqual("place ReShadePreset.ini, place dlss5-feed.cfg", plan.Group(Configs));
        Assert.AreEqual("place nvngx_dlssnr.dll", plan.Group("Placing nvngx_dlssnr.dll"));
        CollectionAssert.AreEqual(CachedComponents.Bytes("feeder", "dlss5-feed.addon64"), plan.Placed("dlss5-feed.addon64"));
        CollectionAssert.AreEqual(CachedComponents.Bytes("lumenite", "lumenite_Compute.fxh"), plan.Placed("reshade-shaders/Shaders/include/lumenite_Compute.fxh"));
        Assert.AreEqual(
            "[ADDON]\r\nAddonPath=.\\\r\n\r\n[RenoDX.DLSS5]\r\nNeuralUplift=1\r\n\r\n" + SearchPaths + "PreprocessorDefinitions=DLSS5_MV_PROVIDER=3\r\n",
            plan.Text("ReShade.ini"));
        Assert.AreEqual("Techniques=Lumenite_Kernel@lumenite_Kernel.fx,DLSS5_Feed@DLSS5_Feed.fx\r\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=3\r\n", plan.Text("ReShadePreset.ini"));
        Assert.AreEqual(Defaults, plan.Text("dlss5-feed.cfg"));
        Assert.AreEqual(SmoothMotion, plan.Notes());
        Assert.AreEqual("", plan.Warnings());
        Assert.DoesNotContain("host64", plan.Lines());
    }

    [TestMethod]
    [DataRow(Bitness.Bits32, false, "dlss5-feed.addon32", DisplayName = "a 32-bit game")]
    [DataRow(Bitness.Bits64, true, "dlss5-feed-helper.addon64", DisplayName = "a 64-bit game in helper mode")]
    public async Task The_split_layout_runs_NGX_in_host64_with_its_own_ReShade(Bitness bitness, bool helper, string addOn)
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX11, bitness);
        bed.Settings = RouteSettings.Default with { HelperProcess = helper };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual($"place {addOn}, place host64/renodx-dlss5.addon64", plan.Group(Feeder));
        Assert.AreEqual("place host64/dlss5-feed-host64.exe, place host64/dxgi.dll", plan.Group(Host));
        Assert.AreEqual("place host64/nvngx_dlssnr.dll", plan.Group("Placing nvngx_dlssnr.dll"));
        Assert.AreEqual("place host64/nvngx_dlss.dll", plan.Group("Placing nvngx_dlss.dll"));
        Assert.AreEqual("place ReShadePreset.ini, place dlss5-feed.cfg, place host64/ReShade.ini", plan.Group(Configs));
        CollectionAssert.AreEqual(CachedComponents.Bytes("reshade", "ReShade64.dll"), plan.Placed("host64/dxgi.dll"));
        Assert.AreEqual("[ADDON]\r\nAddonPath=.\\\r\n\r\n[RenoDX.DLSS5]\r\nNeuralUplift=1\r\n", plan.Text("host64/ReShade.ini"));
        Assert.DoesNotContain("RenoDX", plan.Text("ReShade.ini"));
        Assert.AreEqual(Defaults + "host_window=1\n", plan.Text("dlss5-feed.cfg"));
        Assert.AreEqual("", plan.NamedTwice());
    }

    [TestMethod]
    public async Task In_the_split_layout_a_deliberate_off_in_host64s_ReShade_ini_stays()
    {
        using PlanBed bed = new(TreeFile.Text("host64/ReShade.ini", "[RenoDX.DLSS5]\nNeuralUplift=0\n"));
        bed.Settings = RouteSettings.Default with { HelperProcess = true };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("[RenoDX.DLSS5]\nNeuralUplift=0\n\n[ADDON]\nAddonPath=.\\\n", plan.Text("host64/ReShade.ini"));
    }

    [TestMethod]
    public async Task In_the_split_layout_the_host_gets_DLSS_and_the_games_own_beside_it_is_left_alone_when_kept()
    {
        using PlanBed bed = new PlanBed(PlanFolders.GameDlss).Drawing(GraphicsApi.DX11, Bitness.Bits32);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place host64/nvngx_dlss.dll", plan.Group("Placing nvngx_dlss.dll"));
        Assert.DoesNotContain("place nvngx_dlss.dll", plan.Lines());
    }

    [TestMethod]
    public async Task A_renodx_dlss5_beside_the_game_goes_aside_when_the_host_loads_it_and_so_do_the_other_modes_add_ons()
    {
        using PlanBed bed = new(
            TreeFile.Bytes("renodx-dlss5.addon64", GameFolders.Dll("Krish's by hand")),
            TreeFile.Bytes("dlss5-feed.addon64", GameFolders.Dll("the 64-bit feeder by hand")));
        bed.Settings = RouteSettings.Default with { HelperProcess = true };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(plan.Group(Feeder), "aside dlss5-feed.addon64 (Backup), aside renodx-dlss5.addon64 (Backup), place dlss5-feed-helper.addon64", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow(GraphicsApi.OpenGL, null, Headers + ", " + ShaderRouteLines.Vort, "vort_MotionEffects@vort_Motion.fx,", 2, SmoothMotion + " | an OpenGL game gets its motion vectors from VORT: LumeniteFX reads none under OpenGL", DisplayName = "OpenGL")]
    [DataRow(GraphicsApi.DX12, MotionProvider.Vort, Headers + ", " + ShaderRouteLines.Vort, "vort_MotionEffects@vort_Motion.fx,", 2, SmoothMotion, DisplayName = "VORT chosen")]
    [DataRow(GraphicsApi.DX12, MotionProvider.BuiltIn, Headers, "", 5, SmoothMotion + " | motion vectors: DLSS5_Feed.fx's own, built in; nothing else to install or switch on", DisplayName = "the feeder's own")]
    public async Task The_provider_decides_the_shaders_the_technique_and_the_definition(GraphicsApi api, MotionProvider? provider, string shaders, string technique, int definition, string notes)
    {
        using PlanBed bed = new PlanBed().Drawing(api);
        bed.Settings = RouteSettings.Default with { MotionProvider = provider };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual(shaders, plan.Group(Shaders));
        Assert.AreEqual($"Techniques={technique}DLSS5_Feed@DLSS5_Feed.fx\r\nPreprocessorDefinitions=DLSS5_MV_PROVIDER={definition}\r\n", plan.Text("ReShadePreset.ini"));
        Assert.AreEqual(notes, plan.Notes());
    }

    [TestMethod]
    [DataRow(MotionProvider.Generic, "motion vectors come from a generic texMotionVectors shader you install yourself")]
    [DataRow(MotionProvider.Launchpad, "motion vectors come from iMMERSE Launchpad, which you install yourself")]
    public async Task A_provider_the_person_installs_is_warned_about_and_nothing_is_placed_for_it(MotionProvider provider, string warning)
    {
        using PlanBed bed = new() { Settings = RouteSettings.Default with { MotionProvider = provider } };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual(Headers, plan.Group(Shaders));
        StringAssert.StartsWith(plan.Warnings(), warning, StringComparison.Ordinal);
        Assert.AreEqual("Techniques=DLSS5_Feed@DLSS5_Feed.fx\r\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=" + (int)provider + "\r\n", plan.Text("ReShadePreset.ini"));
    }

    [TestMethod]
    public async Task The_persons_preset_keeps_their_techniques_after_ours_and_their_definitions()
    {
        using PlanBed bed = new(TreeFile.Text(
            "ReShadePreset.ini",
            "Techniques=SMAA@SMAA.fx,DLSS5_Feed@DLSS5_Feed.fx\nTechniqueSorting=SMAA@SMAA.fx\nPreprocessorDefinitions=MY_DEF=1,DLSS5_MV_PROVIDER=2\n\n[DLSS5_Feed.fx]\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=2\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual(
            "Techniques=Lumenite_Kernel@lumenite_Kernel.fx,DLSS5_Feed@DLSS5_Feed.fx,SMAA@SMAA.fx\nTechniqueSorting=Lumenite_Kernel@lumenite_Kernel.fx,DLSS5_Feed@DLSS5_Feed.fx,SMAA@SMAA.fx\n"
            + "PreprocessorDefinitions=MY_DEF=1,DLSS5_MV_PROVIDER=3\n\n[DLSS5_Feed.fx]\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=3\n",
            plan.Text("ReShadePreset.ini"));
    }

    [TestMethod]
    public async Task The_search_paths_gain_ours_after_the_persons_own()
    {
        using PlanBed bed = new(TreeFile.Text(
            "ReShade.ini",
            "[GENERAL]\nEffectSearchPaths=C:\\mine\\**\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**,C:\\tex\nPresetPath=.\\ReShadePreset.ini\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(
            plan.Text("ReShade.ini"),
            "[GENERAL]\nEffectSearchPaths=C:\\mine\\**,.\\reshade-shaders\\Shaders\\**\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**,C:\\tex\nPresetPath=.\\ReShadePreset.ini\n",
            StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_preset_the_persons_ReShade_ini_names_in_the_games_folder_is_the_one_the_feed_is_written_in()
    {
        using PlanBed bed = new(
            TreeFile.Text("ReShade.ini", "[GENERAL]\nPresetPath=.\\presets\\Mine.ini\n"),
            TreeFile.Text("presets/Mine.ini", "Techniques=SMAA@SMAA.fx\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place presets/Mine.ini, place dlss5-feed.cfg", plan.Group(Configs));
        Assert.AreEqual("Techniques=Lumenite_Kernel@lumenite_Kernel.fx,DLSS5_Feed@DLSS5_Feed.fx,SMAA@SMAA.fx\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=3\n", plan.Text("presets/Mine.ini"));
        StringAssert.Contains(plan.Text("ReShade.ini"), "PresetPath=.\\presets\\Mine.ini\n", StringComparison.Ordinal);
        Assert.AreEqual(SmoothMotion, plan.Notes());
    }

    [TestMethod]
    public async Task A_preset_named_by_its_full_path_in_the_games_folder_is_the_one_the_feed_is_written_in()
    {
        using PlanBed bed = new(TreeFile.Text("presets/Mine.ini", "Techniques=SMAA@SMAA.fx\n"));
        await File.WriteAllTextAsync(bed.Tree.PathOf("ReShade.ini"), $"[GENERAL]\nPresetPath={bed.Tree.PathOf("presets/Mine.ini")}\n", Ct);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place presets/Mine.ini, place dlss5-feed.cfg", plan.Group(Configs));
    }

    [TestMethod]
    [DataRow(@"..\Shared\Mine.ini", DisplayName = "outside the game's folder")]
    [DataRow(@".\ReShade.ini", DisplayName = "ReShade.ini itself")]
    public async Task A_preset_the_feed_cannot_be_written_in_gives_way_to_ours_with_a_note(string preset)
    {
        using PlanBed bed = new(TreeFile.Text("ReShade.ini", $"[GENERAL]\nPresetPath={preset}\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place ReShadePreset.ini, place dlss5-feed.cfg", plan.Group(Configs));
        StringAssert.Contains(plan.Text("ReShade.ini"), "PresetPath=.\\ReShadePreset.ini\n", StringComparison.Ordinal);
        Assert.Contains($"ReShade.ini named the preset {preset}, which the tool does not edit", plan.Notes());
    }

    [TestMethod]
    public async Task A_provider_the_previous_install_placed_leaves_the_preset_when_another_is_chosen()
    {
        using PlanBed bed = new();
        await InstallAsync(bed);
        bed.Settings = RouteSettings.Default with { MotionProvider = MotionProvider.Vort };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(plan.Text("ReShadePreset.ini"), "Techniques=vort_MotionEffects@vort_Motion.fx,DLSS5_Feed@DLSS5_Feed.fx\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task The_persons_keys_and_overlay_settings_come_over_from_their_newest_other_install()
    {
        using var older = GameTree.Of(TreeFile.Text("Older/ReShade.ini", "[INPUT]\nKeyOverlay=35,0,0,0\n"));
        using var newer = GameTree.Of(TreeFile.Text("Newer/ReShade.ini", "[INPUT]\nKeyOverlay=36,0,0,0\nKeyScreenshot=44,0,0,0\n[STYLE]\nFontSize=16\n[GENERAL]\nEffectSearchPaths=C:\\mine\n"));
        File.SetLastWriteTimeUtc(older.PathOf("Older/ReShade.ini"), DateTime.UtcNow.AddDays(-2));
        using PlanBed bed = new(TreeFile.Text("ReShade.ini", "[INPUT]\nKeyScreenshot=45,0,0,0\n"));
        bed.OtherInstalls = [older.PathOf("Older"), newer.PathOf("Newer")];

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        string ini = plan.Text("ReShade.ini");
        StringAssert.StartsWith(ini, "[INPUT]\nKeyScreenshot=45,0,0,0\nKeyOverlay=36,0,0,0\n", StringComparison.Ordinal);
        StringAssert.Contains(ini, "[STYLE]\nFontSize=16\n", StringComparison.Ordinal);
        Assert.DoesNotContain("mine", ini);
        Assert.Contains("ReShade key bindings and overlay settings carried over from Newer", plan.Notes());
    }

    [TestMethod]
    public async Task Nothing_is_carried_over_on_another_route_or_from_an_install_without_those_keys()
    {
        using var other = GameTree.Of(TreeFile.Text("Other/ReShade.ini", "[INPUT]\nKeyOverlay=36,0,0,0\n"));
        using var bare = GameTree.Of(TreeFile.Text("Bare/ReShade.ini", "[GENERAL]\nPresetPath=x\n"));
        using PlanBed native = new() { OtherInstalls = [other.PathOf("Other")] };
        using PlanBed feeder = new() { OtherInstalls = [bare.PathOf("Bare")] };

        InstallPlan onNative = await native.PlanAsync(Ct);
        InstallPlan fromBare = await feeder.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.DoesNotContain("KeyOverlay", onNative.Text("ReShade.ini"));
        Assert.DoesNotContain("carried over", onNative.Notes() + fromBare.Notes());
    }

    [TestMethod]
    public async Task A_Direct3D_9_game_goes_through_DXVK_with_the_feeder_in_its_own_folder()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX9, Bitness.Bits32);
        bed.WithLayerFolder();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        Assert.AreEqual("place d3d9.dll", plan.Group("Placing DXVK"));
        Assert.AreEqual("layer VulkanLayer32", plan.Group("Registering ReShade's Vulkan layer"));
        StringAssert.StartsWith(plan.Group(Host), "place host64/dlss5-feed-host64.exe", StringComparison.Ordinal);
    }

    private async Task InstallAsync(PlanBed bed) => Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));
}
