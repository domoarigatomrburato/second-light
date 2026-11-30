using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>DXVK on native and the bridge: which files go where, from which archive folder, and what is backed up.</summary>
[TestClass]
public sealed class DxvkPlanTests(TestContext testContext)
{
    private const string Dxvk = "Placing DXVK";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Native_on_Direct3D_11_with_the_box_ticked_goes_through_DXVK_and_ReShades_layer()
    {
        using PlanBed bed = PlanFolders.BusyBed().WithTwoCards().Drawing(GraphicsApi.DX11).ReEngine().ThroughDxvk();

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(
            """
            Taking other add-ons and ReShade copies out of the way
            Moving the game's older Direct3D compiler aside
            Placing DXVK
            Placing REFramework
            Registering ReShade's Vulkan layer
            Writing ReShade.ini
            Placing nvngx_dlssnr.dll
            Placing nvngx_dlss.dll
            Swapping nvngx_dlssd.dll
            Placing the renodx-dlss5 add-on
            Setting Windows' graphics preference
            """.ReplaceLineEndings("\n"),
            plan.GroupNames());
    }

    [TestMethod]
    [DataRow(RouteId.Native, GraphicsApi.DX11, "Game.exe", true, "Placing the renodx-dlss5 add-on", DisplayName = "native, Direct3D 11, the box ticked")]
    [DataRow(RouteId.Native, GraphicsApi.DX9, "Game.exe", null, "Placing the renodx-dlss5 add-on", DisplayName = "native, Direct3D 9, forced")]
    [DataRow(RouteId.Native, GraphicsApi.DX8, "Game.exe", false, "Placing the renodx-dlss5 add-on", DisplayName = "native, Direct3D 8, forced whatever the box says")]
    [DataRow(RouteId.Bridge, GraphicsApi.DX11, "mgsvtpp.exe", null, "Placing the bridge and renodx-dlss5 add-ons\nWriting dlss5-bridge.cfg", DisplayName = "bridge, a game known to need it, by default")]
    [DataRow(RouteId.Bridge, GraphicsApi.Vulkan, "MGSVTPP.EXE", null, "Placing the bridge and renodx-dlss5 add-ons\nWriting dlss5-bridge.cfg", DisplayName = "bridge, a known game set to Vulkan by hand")]
    public async Task Through_DXVK_an_RE_Engine_game_gets_DXVK_then_REFramework_then_ReShades_layer(RouteId route, GraphicsApi api, string executable, bool? box, string own)
    {
        using PlanBed bed = new PlanBed().ReEngine().Drawing(api, api == GraphicsApi.DX8 ? Bitness.Bits32 : Bitness.Bits64, executable);
        bed.Settings = RouteSettings.Default with { Dxvk = box };

        InstallPlan plan = await bed.PlanAsync(Ct, route: route);

        Assert.AreEqual(
            "Placing DXVK\nPlacing REFramework\nRegistering ReShade's Vulkan layer\nWriting ReShade.ini\nPlacing nvngx_dlssnr.dll\nPlacing nvngx_dlss.dll\n" + own,
            plan.GroupNames());
    }

    [TestMethod]
    [DataRow(GraphicsApi.DX11, Bitness.Bits64, "x64", "dxgi.dll")]
    [DataRow(GraphicsApi.DX9, Bitness.Bits32, "x32", "d3d9.dll")]
    [DataRow(GraphicsApi.DX8, Bitness.Bits32, "x32", "d3d8.dll")]
    [DataRow(GraphicsApi.DX9, Bitness.Bits64, "x64", "d3d9.dll")]
    public async Task DXVKs_files_come_from_the_archive_folder_of_the_games_architecture(GraphicsApi api, Bitness bitness, string folder, string name)
    {
        using PlanBed bed = new PlanBed().Drawing(api, bitness).ThroughDxvk();

        InstallPlan plan = await bed.PlanAsync(Ct);

        CollectionAssert.AreEqual(CachedComponents.Bytes("dxvk", $"{folder}/{name}"), plan.Placed(name));
    }

    [TestMethod]
    [DataRow(GraphicsApi.DX11, "place dxgi.dll, place d3d11.dll")]
    [DataRow(GraphicsApi.DX9, "place d3d9.dll")]
    [DataRow(GraphicsApi.DX8, "place d3d8.dll, place d3d9.dll")]
    public async Task DXVKs_files_follow_the_api(GraphicsApi api, string placed)
    {
        using PlanBed bed = new PlanBed().Drawing(api, Bitness.Bits32).ThroughDxvk();

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(placed, plan.Group(Dxvk));
    }

    [TestMethod]
    public async Task Through_DXVK_ReShade_takes_no_proxy_and_the_note_asks_for_a_borderless_window()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX9);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.IsEmpty(plan.Group("Placing ReShade"));
        Assert.AreEqual("layer VulkanLayer64", plan.Group("Registering ReShade's Vulkan layer"));
        Assert.Contains("the game runs on Vulkan through DXVK: use a borderless window, not exclusive fullscreen", plan.Notes());
    }

    [TestMethod]
    public async Task Off_DXVK_there_is_no_DXVK_step_and_no_note()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX11);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.IsEmpty(plan.Group(Dxvk));
        Assert.DoesNotContain("DXVK", plan.Notes());
    }

    [TestMethod]
    [DataRow(Bitness.Bits64, "bin/win64/d3d9.dll")]
    [DataRow(Bitness.Bits32, "bin/d3d9.dll")]
    public async Task A_Source_engine_game_gets_d3d9_beside_the_renderer_of_its_own_architecture(Bitness bitness, string path)
    {
        using PlanBed bed = new PlanBed(
            TreeFile.Bytes("bin/win64/shaderapidx9.dll", new TestPe().ToBytes()),
            TreeFile.Bytes("bin/shaderapidx9.dll", new TestPe(TestPe.I386).ToBytes())).Drawing(GraphicsApi.DX9, bitness);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("place " + path, plan.Group(Dxvk));
    }

    [TestMethod]
    public async Task A_Source_engine_renderer_of_the_other_architecture_leaves_d3d9_beside_the_executable()
    {
        using PlanBed bed = new PlanBed(TreeFile.Bytes("bin/shaderapidx9.dll", new TestPe().ToBytes())).Drawing(GraphicsApi.DX9, Bitness.Bits32);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("place d3d9.dll", plan.Group(Dxvk));
    }

    [TestMethod]
    public async Task Whatever_sits_under_a_DXVK_name_and_is_not_ours_is_backed_up_by_DXVKs_own_step()
    {
        using PlanBed bed = new PlanBed(
            TreeFile.Bytes("dxgi.dll", Markers.ReShadeDll),
            TreeFile.Bytes("d3d11.dll", Markers.Carrying("DXVK")),
            TreeFile.Bytes("d3d12.dll", Markers.ReShadeDll)).Drawing(GraphicsApi.DX11).ThroughDxvk();
        bed.WithLayerFolder();

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("aside d3d12.dll (Backup)", plan.Group("Taking other add-ons and ReShade copies out of the way"));
        Assert.AreEqual("place dxgi.dll, place d3d11.dll", plan.Group(Dxvk));
        StringAssert.EndsWith(await bed.PreviewedAsync(plan, Ct), "| d3d12.dll, dxgi.dll, d3d11.dll", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_ReShade_the_previous_install_moved_aside_under_a_DXVK_name_comes_back_on_uninstall_after_DXVK_took_the_name()
    {
        using PlanBed bed = new PlanBed(TreeFile.Bytes("d3d11.dll", Markers.ReShadeDll)).Drawing(GraphicsApi.DX11);
        bed.WithLayerFolder();
        _ = await bed.InstallAsync(Ct);

        _ = await bed.ThroughDxvk().InstallAsync(Ct);
        bool taken = !bed.Bed.Holds("d3d11.dll", Markers.ReShadeDll);
        _ = await bed.Bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(taken, "DXVK took d3d11.dll");
        Assert.IsTrue(bed.Bed.Holds("d3d11.dll", Markers.ReShadeDll));
    }

    [TestMethod]
    [DataRow(RouteId.Native, GraphicsApi.DX11)]
    [DataRow(RouteId.Bridge, GraphicsApi.DX11)]
    [DataRow(RouteId.Native, GraphicsApi.DX9)]
    [DataRow(RouteId.Native, GraphicsApi.DX8)]
    [DataRow(RouteId.Upstream, GraphicsApi.DX12)]
    [DataRow(RouteId.Renodx, GraphicsApi.DX9)]
    public async Task No_path_is_named_by_two_steps(RouteId route, GraphicsApi api)
    {
        using PlanBed bed = new PlanBed([.. PlanFolders.Busy, .. PlanFolders.Taken]).ReEngine().Drawing(api, api == GraphicsApi.DX8 ? Bitness.Bits32 : Bitness.Bits64).ThroughDxvk();
        bed.Settings = bed.Settings with { KeepGameDlss = false, RayReconstructionLabel = "1.0" };

        InstallPlan plan = await bed.PlanAsync(Ct, route: route);

        Assert.AreEqual("", plan.NamedTwice());
    }
}

/// <summary>REFramework's <c>dinput8.dll</c> on an RE Engine game, placed before ReShade, backed up by the record's word.</summary>
[TestClass]
public sealed class ReframeworkPlanTests(TestContext testContext)
{
    private const string Reframework = "Placing REFramework";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task REFrameworks_dinput8_goes_in_before_ReShade_and_a_dinput8_not_ours_is_backed_up()
    {
        using PlanBed bed = new PlanBed(PlanFolders.OwnDinput8).ReEngine();

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("place dinput8.dll", plan.Group(Reframework));
        Assert.Contains("Placing REFramework\nPlacing ReShade\n", plan.GroupNames());
        CollectionAssert.AreEqual(CachedComponents.Bytes("reframework", "dinput8.dll"), plan.Placed("dinput8.dll"));
        StringAssert.EndsWith(await bed.PreviewedAsync(plan, Ct), "| dinput8.dll", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task REFrameworks_dinput8_of_ours_is_replaced_without_a_backup()
    {
        using PlanBed bed = new PlanBed(PlanFolders.OwnDinput8).ReEngine();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        InstallPlan again = await bed.PlanAsync(Ct);

        Assert.AreEqual("place dinput8.dll", again.Group(Reframework));
        StringAssert.EndsWith(await bed.PreviewedAsync(again, Ct), "| ", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Uninstall_gives_the_person_their_own_dinput8_back()
    {
        using PlanBed bed = new PlanBed(PlanFolders.OwnDinput8).ReEngine();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        _ = await bed.Bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(bed.Bed.Holds("dinput8.dll", PlanFolders.OwnDinput8.Content!));
    }

    [TestMethod]
    public async Task A_game_that_is_not_RE_Engine_gets_no_REFramework()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.IsEmpty(plan.Group(Reframework));
        Assert.DoesNotContain("dinput8.dll", plan.Lines());
    }
}
