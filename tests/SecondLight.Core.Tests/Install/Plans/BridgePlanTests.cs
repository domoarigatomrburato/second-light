using System.Text;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary><c>dlss5-bridge.cfg</c> as the bridge route writes it, and the bridge's optical-flow settings.</summary>
[TestClass]
public sealed class BridgePlanTests(TestContext testContext)
{
    private const string Head = "# dlss5-bridge keep\n# written by Second Light; the line above keeps it across bridge versions\n";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_game_with_its_own_DLSS_gets_the_mirror_and_no_substitute_contract()
    {
        using PlanBed bed = new(PlanFolders.GameDlss);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "vk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
        Assert.DoesNotContain("synth", plan.Notes());
    }

    [TestMethod]
    public async Task A_game_without_DLSS_gets_the_substitute_contract_with_a_note()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "vk_mirror=1\nsynth=1\nsynth_after=3\n", plan.Text("dlss5-bridge.cfg"));
        Assert.Contains("dlss5-bridge.cfg: synth=1, synth_after=3, the substitute contract on, since the game has no DLSS of its own", plan.Notes());
    }

    [TestMethod]
    public async Task An_old_file_stamped_keep_keeps_every_key_in_its_order_the_new_keys_after()
    {
        using PlanBed bed = Bed("# dlss5-bridge keep\nunwrap=1\nmy_key = something\nofa_grid=2\nvk_mirror=0\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "unwrap=1\nmy_key=something\nofa_grid=2\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task A_file_the_bridge_wrote_carries_only_the_listed_keys_away_from_its_defaults()
    {
        using PlanBed bed = Bed(
            "# dlss5-bridge 1.4.12\nofa_grid=2\nofa_perf=10\nmv_sign_x=0.0\nmv_sign_y=1\nsource= AUTO \nunwrap=2\nvk_sync=0\nvk_present=1\nlog_level=3\nsynth_after=5\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "ofa_perf=10\nmv_sign_y=1\nunwrap=2\nvk_present=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task An_unstamped_file_keeps_its_keys()
    {
        using PlanBed bed = Bed("ofa_grid=2\nmy_key=1\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "ofa_grid=2\nmy_key=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task The_routes_contract_beats_a_carried_synth()
    {
        using PlanBed bed = Bed("# dlss5-bridge 1.4.12\nsynth=1\nsynth_after=3\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "synth=0\nvk_mirror=1\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task The_persons_optical_flow_choices_beat_everything_with_their_notes()
    {
        using PlanBed bed = Bed("# dlss5-bridge keep\nofa_grid=1\nofa_perf=5\n");
        bed.Settings = RouteSettings.Default with { OfaGrid = OpticalFlowGrid.Coarse, OfaPerf = OpticalFlowLevel.Medium };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "ofa_grid=4\nofa_perf=10\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
        Assert.Contains("dlss5-bridge.cfg: ofa_grid=4, a coarser grid, the cheapest | dlss5-bridge.cfg: ofa_perf=10, medium", plan.Notes());
    }

    [TestMethod]
    public async Task The_stamp_is_the_first_line_after_the_files_own_mark_whatever_the_old_file_began_with()
    {
        using PlanBed bed = Bed("\uFEFF; my notes\r\n\r\n  ofa_perf =  5 \r\nunwrap=2\r\nunwrap=1\r\nnot a key\r\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual("\uFEFF" + Head + "ofa_perf=5\nunwrap=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task Numbers_written_with_a_comma_or_as_floats_compare_as_numbers()
    {
        using PlanBed bed = Bed("# dlss5-bridge 1.4.12\nofa_grid=2,0\nofa_perf=20.0\nmv_sign_x=-1,0\nunwrap=oops\nsource=depth\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "mv_sign_x=-1,0\nsource=depth\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public void The_optical_flow_settings_show_on_the_bridge_only()
    {
        RouteFacts game = RouteFactsBeds.Game();

        Assert.IsTrue(ShownSettings.For(RouteId.Bridge, game, RouteSettings.Default).IsSupersetOf([RouteSetting.OfaGrid, RouteSetting.OfaPerf]));
        foreach (RouteId route in Enum.GetValues<RouteId>().Where(route => route != RouteId.Bridge))
        {
            Assert.IsFalse(ShownSettings.For(route, game, RouteSettings.Default).Overlaps([RouteSetting.OfaGrid, RouteSetting.OfaPerf]), route.ToString());
        }
    }

    [TestMethod]
    public async Task A_route_change_resets_the_optical_flow_settings_and_the_plan_reads_them_reset()
    {
        RouteSettings chosen = RouteSettings.Default with { OfaGrid = OpticalFlowGrid.Off, OfaPerf = OpticalFlowLevel.Slow };
        using PlanBed bed = new() { Settings = chosen };

        RouteSettings native = ShownSettings.Reset(RouteId.Native, RouteFactsBeds.Game(), chosen);
        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.IsNull(native.OfaGrid);
        Assert.IsNull(native.OfaPerf);
        Assert.AreEqual(chosen, ShownSettings.Reset(RouteId.Bridge, RouteFactsBeds.Game(), chosen));
        Assert.IsNull(plan.Header.Choices.OfaGrid);
    }

    [TestMethod]
    public async Task Putting_an_optical_flow_choice_back_to_the_default_gives_the_bridge_its_default_again()
    {
        using PlanBed bed = new(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { OfaGrid = OpticalFlowGrid.Finest, OfaPerf = OpticalFlowLevel.Slow } };
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Bridge, Ct));
        bed.Settings = RouteSettings.Default;

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "vk_mirror=1\nsynth=0\nsynth_after=0\nofa_grid=2\nofa_perf=20\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task An_optical_flow_value_set_by_hand_after_an_install_that_chose_none_stays()
    {
        using PlanBed bed = new(PlanFolders.GameDlss);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Bridge, Ct));
        await File.WriteAllTextAsync(bed.Tree.PathOf("dlss5-bridge.cfg"), Head + "ofa_grid=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", Ct);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "ofa_grid=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task A_file_in_UTF_8_without_a_mark_keeps_its_non_ASCII_values()
    {
        using PlanBed bed = Bed("my_key=café\n");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Bridge);

        Assert.AreEqual(Head + "my_key=café\nvk_mirror=1\nsynth=0\nsynth_after=0\n", plan.Text("dlss5-bridge.cfg"));
    }

    [TestMethod]
    public async Task A_file_in_UTF_16_is_written_back_in_UTF_16_with_its_mark()
    {
        using PlanBed bed = new(PlanFolders.GameDlss, TreeFile.Bytes("dlss5-bridge.cfg", [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("ofa_grid=1\r\n")]));

        byte[] written = (await bed.PlanAsync(Ct, route: RouteId.Bridge)).Placed("dlss5-bridge.cfg");

        CollectionAssert.AreEqual(new byte[] { 0xFF, 0xFE }, written[..2]);
        Assert.AreEqual(Head + "ofa_grid=1\nvk_mirror=1\nsynth=0\nsynth_after=0\n", Encoding.Unicode.GetString(written, 2, written.Length - 2));
    }

    // A game shipping its own DLSS, with dlss5-bridge.cfg as old.
    private static PlanBed Bed(string old) => new(PlanFolders.GameDlss, TreeFile.Text("dlss5-bridge.cfg", old));
}
