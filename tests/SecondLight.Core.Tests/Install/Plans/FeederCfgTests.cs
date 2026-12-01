using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The feeder's <c>dlss5-feed.cfg</c>: its keys kept, the defaults it lacks, the person's choices, the host's window.</summary>
[TestClass]
public sealed class FeederCfgTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_cfg_keeps_its_keys_writes_comma_decimals_with_a_full_stop_and_adds_the_defaults_it_lacks()
    {
        using PlanBed bed = new(TreeFile.Text("dlss5-feed.cfg", "mv_scale_x=1,5\nmy_key = 3\nmode=1\nmy_float=0,500\nmy_list=a,b\nmv_scale_y=1,000\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(plan.Text("dlss5-feed.cfg"), "mv_scale_x=1.5\nmy_key=3\nmode=1\nmy_float=0.500\nmy_list=a,b\nmv_scale_y=1.000\nenabled=1\nhdr=-1\n", StringComparison.Ordinal);
        StringAssert.EndsWith(plan.Text("dlss5-feed.cfg"), "preset=0\nwork_resolution=100\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_UTF_8_cfg_without_a_byte_order_mark_keeps_a_value_outside_ASCII()
    {
        using PlanBed bed = new(TreeFile.Text("dlss5-feed.cfg", "my_path=C:\\Spiele\\Jörg\nmode=1\n"));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(plan.Text("dlss5-feed.cfg"), "my_path=C:\\Spiele\\Jörg\nmode=1\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task The_persons_preset_hdr_and_model_resolution_go_in_the_cfg()
    {
        using PlanBed bed = new PlanBed(TreeFile.Text("dlss5-feed.cfg", "preset=10\nhdr=1\n")).Drawing(GraphicsApi.DX11);
        bed.Settings = RouteSettings.Default with { FeederPreset = DlssPreset.E, FeederHdr = FeederHdr.Sdr, ModelResolution = 75 };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.StartsWith(plan.Text("dlss5-feed.cfg"), "preset=5\nhdr=0\n", StringComparison.Ordinal);
        StringAssert.Contains(plan.Text("dlss5-feed.cfg"), "work_resolution=75\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task The_model_resolution_is_not_read_where_the_dial_is_hidden()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX12);
        bed.Settings = RouteSettings.Default with { ModelResolution = 75 };

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.Contains(plan.Text("dlss5-feed.cfg"), "work_resolution=100\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_choice_put_back_to_its_default_writes_the_default_over_the_previous_installs_choice()
    {
        using PlanBed bed = new PlanBed().Drawing(GraphicsApi.DX11);
        bed.Settings = RouteSettings.Default with { ModelResolution = 75 };
        await InstallAsync(bed);
        bed.Settings = RouteSettings.Default;

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.Contains(plan.Text("dlss5-feed.cfg"), "work_resolution=100\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_model_resolution_another_route_wrote_leaves_a_hand_edited_work_resolution_alone()
    {
        using PlanBed bed = new PlanBed(TreeFile.Text("dlss5-feed.cfg", "work_resolution=50\n")).Drawing(GraphicsApi.DX11);

        InstallPlan plan = await bed.PlanAfterAsync(RouteId.Feeder, RouteId.OptiScaler, ComponentIds.OptiScaler, RouteSettings.Default with { ModelResolution = 75 }, Ct);

        StringAssert.Contains(plan.Text("dlss5-feed.cfg"), "work_resolution=50\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Leaving_the_split_layout_puts_the_host_window_back_to_off()
    {
        using PlanBed bed = new() { Settings = RouteSettings.Default with { HelperProcess = true } };
        await InstallAsync(bed);
        bed.Settings = RouteSettings.Default;

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Feeder);

        StringAssert.EndsWith(plan.Text("dlss5-feed.cfg"), "host_window=0\n", StringComparison.Ordinal);
    }

    private async Task InstallAsync(PlanBed bed) => Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));
}
