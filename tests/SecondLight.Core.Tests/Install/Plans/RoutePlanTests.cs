using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What upstream, bridge and renodx install over the ReShade base, each route's groups in their fixed order.</summary>
[TestClass]
public sealed class RoutePlanTests(TestContext testContext)
{
    private const string Base = """
        Taking other add-ons and ReShade copies out of the way
        Moving the game's older Direct3D compiler aside
        Placing ReShade
        Writing ReShade.ini
        Placing nvngx_dlssnr.dll
        """;

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(RouteId.Upstream, "Swapping nvngx_dlssd.dll\nPlacing the neural-upstream add-on")]
    [DataRow(RouteId.Bridge, "Placing nvngx_dlss.dll\nSwapping nvngx_dlssd.dll\nPlacing the bridge and renodx-dlss5 add-ons\nWriting dlss5-bridge.cfg")]
    [DataRow(RouteId.Renodx, "Placing nvngx_dlss.dll\nSwapping nvngx_dlssd.dll\nPlacing ShortFuse's renodx-dlss add-on")]
    public async Task Each_route_is_the_ReShade_base_then_its_own_files_with_the_groups_in_a_fixed_order(RouteId route, string own)
    {
        using PlanBed bed = PlanFolders.BusyBed().WithTwoCards();
        bed.Settings = RouteSettings.Default with { KeepGameDlss = false, RayReconstructionLabel = "1.0" };

        InstallPlan plan = await bed.PlanAsync(Ct, route: route);

        Assert.AreEqual(Lines(Base, own, "Setting Windows' graphics preference"), plan.GroupNames());
    }

    [TestMethod]
    [DataRow(RouteId.Native, "Placing the renodx-dlss5 add-on")]
    [DataRow(RouteId.Upstream, "Placing the neural-upstream add-on")]
    [DataRow(RouteId.Bridge, "Placing the bridge and renodx-dlss5 add-ons\nWriting dlss5-bridge.cfg")]
    [DataRow(RouteId.Renodx, "Placing ShortFuse's renodx-dlss add-on")]
    public async Task An_RE_Engine_game_gets_REFramework_before_ReShade_on_every_route(RouteId route, string own)
    {
        using PlanBed bed = new PlanBed().ReEngine();

        InstallPlan plan = await bed.PlanAsync(Ct, route: route);

        string dlss = route == RouteId.Upstream ? "" : "Placing nvngx_dlss.dll\n";
        Assert.AreEqual(Lines("Placing REFramework\nPlacing ReShade\nWriting ReShade.ini\nPlacing nvngx_dlssnr.dll", dlss + own), plan.GroupNames());
        Assert.AreEqual("place dinput8.dll", plan.Group("Placing REFramework"));
    }

    [TestMethod]
    public async Task Upstream_places_its_add_on_under_its_load_bearing_name_and_no_nvngx_dlss()
    {
        using PlanBed bed = new(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = false } };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Upstream);

        Assert.AreEqual("place nvngx.dll.addon64", plan.Group("Placing the neural-upstream add-on"));
        CollectionAssert.AreEqual(CachedComponents.Bytes("upstream", "nvngx.dll.addon64"), plan.Placed("nvngx.dll.addon64"));
        Assert.DoesNotContain("nvngx_dlss.dll", plan.Lines());
        Assert.AreEqual("nvngx_dlss.dll: this route places none", string.Join(" | ", plan.Header.Skipped));
    }

    [TestMethod]
    public async Task Upstream_gives_its_two_notes()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Upstream);

        Assert.AreEqual(
            "neural-upstream is set up from its 'NR Pre-Upscale' tab in the ReShade overlay; with DLSS frame generation on, set its cadence to Quality (every frame) or expect stutter"
            + " | if the picture only gets darker, the game exposes no exposure buffer: use the native route",
            plan.Notes());
    }

    [TestMethod]
    public async Task Upstream_takes_renodx_dlss5_and_the_other_routes_add_ons_out()
    {
        using PlanBed bed = new(
            TreeFile.Bytes("renodx-dlss5.addon64", GameFolders.Dll("Krish's")),
            TreeFile.Bytes("dlss5-bridge.addon64", GameFolders.Dll("the bridge")));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Upstream);

        Assert.AreEqual("aside dlss5-bridge.addon64 (Backup), aside renodx-dlss5.addon64 (Backup)", plan.Group("Taking other add-ons and ReShade copies out of the way"));
    }

    [TestMethod]
    public async Task Bridge_places_both_add_ons_the_ones_the_purge_table_names()
    {
        using PlanBed bed = new(TreeFile.Bytes("renodx-dlss.addon64", GameFolders.Dll("ShortFuse's")));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual("place dlss5-bridge.addon64, place renodx-dlss5.addon64", plan.Group("Placing the bridge and renodx-dlss5 add-ons"));
        Assert.AreEqual("aside renodx-dlss.addon64 (Backup)", plan.Group("Taking other add-ons and ReShade copies out of the way"));
    }

    [TestMethod]
    public async Task Renodx_places_ShortFuses_add_on_and_takes_Krishs_out()
    {
        using PlanBed bed = new(TreeFile.Bytes("renodx-dlss5.addon64", GameFolders.Dll("Krish's")));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Renodx);

        Assert.AreEqual("place renodx-dlss.addon64", plan.Group("Placing ShortFuse's renodx-dlss add-on"));
        CollectionAssert.AreEqual(CachedComponents.Bytes("renodx_sf", "renodx-dlss.addon64"), plan.Placed("renodx-dlss.addon64"));
        Assert.AreEqual("aside renodx-dlss5.addon64 (Backup)", plan.Group("Taking other add-ons and ReShade copies out of the way"));
    }

    [TestMethod]
    public async Task Renodx_asks_ShortFuses_add_on_for_neural_rendering_only_when_the_key_is_absent()
    {
        using PlanBed fresh = new();
        using PlanBed off = new(TreeFile.Text("ReShade.ini", "[RENODX-DLSS]\nNeuralRenderingEnabled=0\n"));

        string written = (await fresh.PlanAsync(Ct, route: RouteId.Renodx)).Text("ReShade.ini");
        string kept = (await off.PlanAsync(Ct, route: RouteId.Renodx)).Text("ReShade.ini");

        Assert.AreEqual("[ADDON]\r\nAddonPath=.\\\r\n\r\n[RENODX-DLSS]\r\nNeuralRenderingEnabled=1\r\n", written);
        Assert.AreEqual("[RENODX-DLSS]\nNeuralRenderingEnabled=0\n\n[ADDON]\nAddonPath=.\\\n", kept);
    }

    [TestMethod]
    public async Task Mafia_II_starts_with_the_hook_off_and_says_how_to_switch_it_on()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX12, executable: "Mafia II Definitive Edition.exe");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Renodx);

        Assert.AreEqual("[ADDON]\r\nAddonPath=.\\\r\n\r\n[RENODX-DLSS]\r\nNeuralRenderingEnabled=1\r\nDirectNeuralRenderingHookStage=0\r\n", plan.Text("ReShade.ini"));
        Assert.Contains(
            "Mafia II Definitive Edition.exe closes itself when neural rendering is hooked at start, so it starts with the hook off (DirectNeuralRenderingHookStage=0 in ReShade.ini): start the game, open the ReShade overlay and switch neural rendering on there",
            plan.Notes());
    }

    [TestMethod]
    public async Task Mafia_IIs_hook_stage_already_set_is_left_as_it_is_with_a_note()
    {
        using PlanBed bed = new PlanBed(TreeFile.Text("ReShade.ini", "[RENODX-DLSS]\nDirectNeuralRenderingHookStage=2\n")).Drawing(GraphicsApi.DX12, executable: "mafia ii definitive edition.exe");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Renodx);

        StringAssert.Contains(plan.Text("ReShade.ini"), "DirectNeuralRenderingHookStage=2\nNeuralRenderingEnabled=1\n", StringComparison.Ordinal);
        Assert.Contains(
            "DirectNeuralRenderingHookStage is already set in ReShade.ini and was left as it is; set it to 0 if mafia ii definitive edition.exe closes itself at start",
            plan.Notes());
    }

    [TestMethod]
    public async Task Mafia_IIs_hook_stage_the_tool_left_off_says_again_how_to_switch_it_on()
    {
        using PlanBed bed = new PlanBed(TreeFile.Text("ReShade.ini", "[RENODX-DLSS]\nNeuralRenderingEnabled=1\nDirectNeuralRenderingHookStage=0\n")).Drawing(GraphicsApi.DX12, executable: "Mafia II Definitive Edition.exe");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Renodx);

        Assert.Contains("so it starts with the hook off", plan.Notes());
        Assert.DoesNotContain("left as it is", plan.Notes());
    }

    [TestMethod]
    public async Task Another_game_on_renodx_and_Mafia_II_on_another_route_get_no_hook_stage()
    {
        using PlanBed other = new();
        using PlanBed native = new PlanBed().Drawing(GraphicsApi.DX12, executable: "Mafia II Definitive Edition.exe");

        InstallPlan renodx = await other.PlanAsync(Ct, route: RouteId.Renodx);
        InstallPlan mafia = await native.PlanAsync(Ct);

        Assert.DoesNotContain("HookStage", renodx.Text("ReShade.ini"));
        Assert.DoesNotContain("RENODX-DLSS", mafia.Text("ReShade.ini"));
        Assert.DoesNotContain("HookStage", mafia.Notes());
    }

    [TestMethod]
    public async Task A_DXVK_game_on_renodx_keeps_its_proxy()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX9);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Renodx);

        Assert.AreEqual("place d3d9.dll", plan.Group("Placing ReShade"));
        Assert.IsEmpty(plan.Group("Placing DXVK"));
    }

    private static string Lines(params string[] parts) => string.Join("\n", parts.Where(part => part.Length > 0)).ReplaceLineEndings("\n");
}
