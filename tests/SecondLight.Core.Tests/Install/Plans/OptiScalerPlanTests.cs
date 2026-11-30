using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The optiscaler route's plan: the name it loads as, the package as it goes in, what it takes out of the way (routes.md, the optiscaler row).</summary>
[TestClass]
public sealed class OptiScalerPlanTests(TestContext testContext)
{
    private const string Package = "Placing OptiScaler";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_game_shipping_its_own_dxgi_gets_winmm_and_keeps_its_file()
    {
        using PlanBed bed = new(TreeFile.Bytes("dxgi.dll", GameFolders.Dll("the game's dxgi")));

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.Contains("place winmm.dll", plan.Group(Package));
        Assert.DoesNotContain("dxgi.dll", plan.Lines());
        Assert.Contains("OptiScaler is installed instead of ReShade, loading as winmm.dll", plan.Notes());
    }

    [TestMethod]
    public async Task The_names_the_persons_own_frame_generation_files_need_are_skipped()
    {
        using PlanBed bed = new(TreeFile.Bytes("dxgi.dll", GameFolders.Dll("the game's dxgi")))
        {
            Settings = RouteSettings.Default with { OwnFrameGeneration = OwnFrameGeneration.Sm86Winmm },
        };

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.Contains("place version.dll", plan.Group(Package));
        Assert.AreEqual("place winmm.dll, place dlssg_sm86.ini", plan.Group("Placing your own frame generation files"));
    }

    [TestMethod]
    public async Task An_OptiScaler_already_there_is_reused_and_the_persons_choice_wins()
    {
        using PlanBed reused = new(TreeFile.Bytes("dxgi.dll", GameFolders.Dll("the game's dxgi")), TreeFile.Bytes("winmm.dll", Markers.OptiScalerDll));
        using PlanBed chosen = new() { Settings = RouteSettings.Default with { OptiScalerLoadsAs = OptiScalerProxy.Dbghelp } };

        Assert.Contains("place winmm.dll", (await reused.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Group(Package));
        Assert.Contains("place dbghelp.dll", (await chosen.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Group(Package));
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Each 1 MB DLL under an OptiScaler name is read for its marks.
    public async Task Another_OptiScaler_under_another_name_and_the_leftovers_of_releases_before_0_9_are_moved_aside()
    {
        using PlanBed bed = new(
            TreeFile.Bytes("version.dll", Markers.OptiScalerDll),
            TreeFile.Bytes("nvapi64.dll", GameFolders.Dll("old OptiScaler")),
            TreeFile.Text("Remove OptiScaler.bat", "del *"),
            TreeFile.Bytes("dlss5-feed.addon64", GameFolders.Dll("the feeder")));

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual(
            "aside version.dll (Backup), aside nvapi64.dll (Backup), aside Remove OptiScaler.bat (Backup), aside dlss5-feed.addon64 (Backup)",
            plan.Group("Taking other add-ons and ReShade copies out of the way"));
        Assert.Contains("place dxgi.dll", plan.Group(Package));
        Assert.Contains("another OptiScaler (version.dll) was backed up and moved aside: two copies fight", plan.Notes());
        Assert.Contains("files an OptiScaler before 0.9 left (nvapi64.dll, Remove OptiScaler.bat) were backed up and moved aside", plan.Notes());
    }

    [TestMethod]
    public async Task A_foreign_nvngx_dll_both_a_leftover_and_another_routes_add_on_is_moved_aside_once()
    {
        using PlanBed bed = new(TreeFile.Bytes("nvngx.dll", GameFolders.Dll("somebody's nvngx")));

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual("aside nvngx.dll (Backup)", plan.Group("Taking other add-ons and ReShade copies out of the way"));
        Assert.AreEqual("", plan.NamedTwice());
    }

    [TestMethod]
    public async Task The_package_goes_in_whole_its_dll_renamed_without_symbols_setup_scripts_or_its_own_settings_file()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual(
            "Licenses/LICENSE.txt, OptiScaler/amd_fidelityfx_framegeneration_dx12.dll, OptiScaler/amd_fidelityfx_loader_dx12.dll, dxgi.dll, nvngx.dll_dlssnr.dll",
            plan.SortedPaths(Package));
        CollectionAssert.AreEqual(GameFolders.Dll("OptiScaler"), plan.Placed("dxgi.dll"));
        Assert.AreEqual("", plan.NamedTwice());
    }

    [TestMethod]
    public async Task Beside_it_go_nvngx_dlssnr_and_for_a_game_without_DLSS_of_its_own_nvngx_dlss()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual("place nvngx_dlssnr.dll", plan.Group("Placing nvngx_dlssnr.dll"));
        Assert.AreEqual("place nvngx_dlss.dll", plan.Group("Placing nvngx_dlss.dll"));
    }

    [TestMethod]
    public async Task A_game_with_its_own_DLSS_gets_no_nvngx_dlss()
    {
        using PlanBed bed = new(PlanFolders.GameDlss);

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual("", plan.Group("Placing nvngx_dlss.dll"));
        Assert.AreEqual("nvngx_dlss.dll: this route places none", string.Join(" | ", plan.Header.Skipped));
    }
}
