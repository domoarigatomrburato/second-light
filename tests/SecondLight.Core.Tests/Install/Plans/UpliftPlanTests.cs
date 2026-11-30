using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The uplift route's plan: GITC-Uplift over the ReShade base, its runtime in a folder of its own (routes.md, the uplift row).</summary>
[TestClass]
public sealed class UpliftPlanTests(TestContext testContext)
{
    private const string Uplift = "Placing the GITC-Uplift add-ons and shaders";
    private const string Neighbour = "Moving another nvngx_dlssnr.dll out of GITC-Uplift's way";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Uplift_places_its_add_ons_and_shaders_its_runtime_in_its_own_folder_and_no_nvngx_dlss()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Uplift);

        Assert.AreEqual(
            "place gitc-uplift.addon64, place gitc-uplift.addon32, place gitc-uplift-helper64.exe, place reshade-shaders/Shaders/Uplift.fx, place reshade-shaders/Shaders/UpliftMask.fx",
            plan.Group(Uplift));
        Assert.AreEqual("place GITC-Uplift/nvngx_dlssnr.dll", plan.Group("Placing nvngx_dlssnr.dll"));
        CollectionAssert.AreEqual(CachedComponents.Bytes(ComponentIds.Uplift, "Uplift.fx"), plan.Placed("reshade-shaders/Shaders/Uplift.fx"));
        Assert.AreEqual("", plan.Group(Neighbour), "nothing beside the executable to move");
        Assert.AreEqual("nvngx_dlss.dll: this route places none", string.Join(" | ", plan.Header.Skipped));
        StringAssert.EndsWith(
            plan.Text("ReShade.ini"),
            "[GENERAL]\r\nEffectSearchPaths=.\\reshade-shaders\\Shaders\\**\r\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**\r\nPresetPath=.\\ReShadePreset.ini\r\n",
            StringComparison.Ordinal);
        Assert.AreEqual(
            "GITC-Uplift starts switched off: start the game, open ReShade, go to the GITC Uplift tab and tick Enable. The card at the top of that tab says whether it works; its lines in ReShade.log start with [Uplift]",
            plan.Notes());
    }

    [TestMethod]
    public async Task The_search_paths_gain_ours_after_the_persons_own()
    {
        using PlanBed bed = new(TreeFile.Text("ReShade.ini", "[GENERAL]\r\nEffectSearchPaths=D:\\Shaders\\**\r\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Uplift);

        StringAssert.Contains(plan.Text("ReShade.ini"), "[GENERAL]\r\nEffectSearchPaths=D:\\Shaders\\**,.\\reshade-shaders\\Shaders\\**\r\nTextureSearchPaths=.\\reshade-shaders\\Textures\\**\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Somebody_elses_nvngx_dlssnr_beside_the_executable_is_moved_aside()
    {
        using PlanBed bed = new(TreeFile.Bytes("nvngx_dlssnr.dll", GameFolders.Dll("another mod's")));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Uplift);

        Assert.AreEqual("aside nvngx_dlssnr.dll (Backup)", plan.Group(Neighbour));
        Assert.Contains("a nvngx_dlssnr.dll beside the executable was backed up and moved aside: on RTX 50 it would load before GITC-Uplift's own", plan.Notes());
    }

    [TestMethod]
    public async Task A_32_bit_game_gets_the_graphics_preference_for_the_helper_too()
    {
        using PlanBed bits32 = new PlanBed().WithTwoCards().Drawing(GraphicsApi.DX11, Bitness.Bits32);
        using PlanBed bits64 = new PlanBed().WithTwoCards();

        Assert.AreEqual("preference Game.exe, preference gitc-uplift-helper64.exe", (await bits32.PlanAsync(Ct, route: RouteId.Uplift)).Group("Setting Windows' graphics preference"));
        Assert.AreEqual("preference Game.exe", (await bits64.PlanAsync(Ct, route: RouteId.Uplift)).Group("Setting Windows' graphics preference"));
    }

    [TestMethod]
    public async Task On_Vulkan_a_ReShade_older_than_6_8_0_is_refused_once_gathered()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.Vulkan);
        bed.WithLayerFolder();

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.Uplift, Ct);
        bed.Files.Version(ComponentIds.ReShade, "6.7.3");
        string refused = await bed.GatheredRefusedAsync(plan, Ct);
        bed.Files.Version(ComponentIds.ReShade, "6.8.0");
        string allowed = await bed.GatheredRefusedAsync(plan, Ct);

        Assert.AreEqual(
            "UpliftReShade: GITC-Uplift needs ReShade 6.8.0 or newer on Vulkan and OpenGL games, and the newest this PC can get is 6.7.3. Try again later, or choose another route.",
            refused);
        Assert.AreEqual("", allowed);
    }
}
