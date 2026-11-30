using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// What the remix route places (remix.md, "The remix route: what install does"): <c>nvngx_dlssnr.dll</c> into the mod's
/// <c>.trex</c>, the one <c>rtx.conf</c> line where the location rule finds the file, every ReShade out of the game and the Remix
/// bridge left alone, and its notes.
/// </summary>
[TestClass]
public sealed class RemixPlanTests(TestContext testContext)
{
    private const string CleanUp = "Taking other add-ons and ReShade copies out of the way";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_neural_pass_goes_into_the_trex_and_the_rtx_conf_beside_it_gets_the_line()
    {
        using PlanBed bed = RemixBeds.Game("bin/.trex", "rtx.neuralUplift", RemixBeds.Conf("bin/rtx.conf"), RemixBeds.Conf("rtx.conf"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual(
            "Placing nvngx_dlssnr.dll: place bin/.trex/nvngx_dlssnr.dll\nSwitching the neural pass on in rtx.conf: SetConfigKey bin/rtx.conf",
            plan.Lines());
        Assert.AreEqual(new SetConfigKey("bin/rtx.conf", null, "rtx.neuralUplift.enable", "True"), plan.Edit());
    }

    [TestMethod]
    public async Task With_none_beside_the_trex_the_game_folders_rtx_conf_gets_the_line()
    {
        using PlanBed bed = RemixBeds.Game("bin/.trex", "rtx.neuralRendering", RemixBeds.Conf("rtx.conf"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual(new SetConfigKey("rtx.conf", null, GameFolders.RtxNeuralKey, "True"), plan.Edit());
    }

    [TestMethod]
    public async Task A_runtime_carrying_both_prefixes_is_the_newer_forks()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralUplift rtx.neuralRendering", RemixBeds.Conf("rtx.conf"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual(GameFolders.RtxNeuralKey, plan.Edit().Key);
    }

    [TestMethod]
    public async Task With_no_rtx_conf_a_new_one_goes_where_the_game_starts()
    {
        using PlanBed bed = RemixBeds.Game("bin/.trex", "rtx.neuralRendering");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual($"{GameFolders.RtxNeuralKey} = True\n", plan.Text("bin/rtx.conf"));
    }

    [TestMethod]
    public async Task Every_ReShade_goes_and_the_Remix_bridge_under_d3d9_stays()
    {
        using PlanBed bed = RemixBeds.Game(
            "bin/.trex",
            "rtx.neuralRendering",
            TreeFile.Bytes("bin/d3d9.dll", GameFolders.Dll("the Remix bridge")),
            TreeFile.Bytes("bin/dxgi.dll", Markers.ReShadeDll),
            TreeFile.Bytes("d3d11.dll", Markers.ReShadeDll),
            TreeFile.Bytes("d3d9.dll", GameFolders.Dll("the Remix bridge")));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("aside d3d11.dll (Backup), aside bin/dxgi.dll (Backup)", plan.Group(CleanUp));
    }

    [TestMethod]
    public async Task A_ReShade_under_d3d9_goes_too()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering", TreeFile.Bytes("d3d9.dll", Markers.ReShadeDll));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("aside d3d9.dll (Backup)", plan.Group(CleanUp));
    }

    [TestMethod]
    public async Task The_notes_say_where_the_pass_is_switched_and_name_no_ReShade_overlay()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.Contains("Alt+X opens the Remix menu", plan.Notes());
        Assert.Contains("beta: all this does is put nvngx_dlssnr.dll beside the Remix runtime", plan.Notes());
        Assert.DoesNotContain("overlay", plan.Notes());
        Assert.AreEqual("", plan.Warnings());
    }
}
