using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>remix.md, "Uninstall of the remix route": the folder handed back as it was, <c>rtx.conf</c> byte for byte.</summary>
[TestClass]
public sealed class RemixUndoTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(RtxConf.NoFinalNewline)]
    [DataRow(RtxConf.KeyFalse)]
    [DataRow(RtxConf.FinalNewline)]
    [DataRow(RtxConf.Crlf)]
    public async Task Uninstall_hands_rtx_conf_back_byte_for_byte(RtxConf conf)
    {
        using PlanBed bed = Mod(conf);

        await bed.AssertUninstallRestoresAsync(RouteId.Remix, Ct, "rtx.conf");
    }

    [TestMethod]
    public async Task Uninstall_deletes_an_rtx_conf_of_ours_while_it_is_as_written()
    {
        using PlanBed bed = RemixBeds.Game("bin/.trex", "rtx.neuralRendering");

        await bed.AssertUninstallRestoresAsync(RouteId.Remix, Ct);
    }

    [TestMethod]
    public async Task An_rtx_conf_of_ours_is_written_again_by_a_reinstall_not_edited()
    {
        using PlanBed bed = RemixBeds.Game(".trex", "rtx.neuralRendering");
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual($"{GameFolders.RtxNeuralKey} = True\n", plan.Text("rtx.conf"));
    }

    [TestMethod]
    public async Task The_line_is_set_once_and_a_reinstall_changes_nothing()
    {
        using PlanBed bed = Mod(RtxConf.NoFinalNewline);
        TreeSnapshot before = bed.Bed.Snapshot();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));

        Assert.AreEqual($"rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2\n{GameFolders.RtxNeuralKey} = True\n", bed.Bed.Read("rtx.conf"));
        _ = await bed.Bed.UninstallFinishedAsync(Ct);
        before.AssertSame(bed.Bed.Snapshot(), "rtx.conf");
    }

    [TestMethod]
    public async Task A_route_switch_once_the_mod_is_gone_hands_rtx_conf_back_byte_for_byte()
    {
        using PlanBed bed = Mod(RtxConf.NoFinalNewline);
        byte[] conf = bed.Bed.Bytes("rtx.conf");
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));
        Directory.Delete(bed.Tree.PathOf(".trex"), recursive: true);

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Native, Ct));

        CollectionAssert.AreEqual(conf, bed.Bed.Bytes("rtx.conf"));
    }

    // GTA IV's shape: the runtime with the neural pass beside the executable, and the mod's rtx.conf as conf says.
    private static PlanBed Mod(RtxConf conf) =>
        new([.. GameFolders.Remix(conf).Select(file => file.Path.EndsWith("d3d9.dll", StringComparison.Ordinal) ? TreeFile.Bytes(file.Path, RemixBeds.Runtime("rtx.neuralRendering")) : file)]);
}
