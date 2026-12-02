using SecondLight.Core.Records;
using SecondLight.Core.Tests.Executables;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// How a DLSS 5 install and the update stack (dlss-updates.md): one path, one entry, one owner. A route install leaving the
/// runtimes alone keeps the update's entries; one placing its own build takes the entry over, so removing DLSS 5 puts the game's
/// own back, and its preview says so.
/// </summary>
[TestClass]
public sealed class LayerStackTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_route_install_leaving_the_runtimes_alone_keeps_the_updates_entries_and_their_removal_keeps_them_still()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        _ = await bed.CommitAsync(bed.Route(), Ct);
        string installed = await bed.LayersAsync(Ct);
        _ = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.AreEqual($"{Dlss} update|{Dlssg} update|{RouteDxgi} dlss5|{RouteShader} dlss5", installed);
        Assert.AreEqual($"{Dlss} update|{Dlssg} update", await bed.LayersAsync(Ct));
        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss) && bed.Holds(Dlssg, NvidiaDlssg));
    }

    [TestMethod]
    public async Task A_route_install_placing_its_own_build_takes_the_entry_over_and_its_removal_puts_the_games_own_back()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        _ = await bed.CommitAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);
        string installed = await bed.LayersAsync(Ct);
        bool backupKept = bed.Holds(LayerDisk.Backup(Dlss), GameDlss);
        _ = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.AreEqual($"{Dlssg} update|{RouteDxgi} dlss5|{RouteShader} dlss5|{Dlss} dlss5", installed);
        Assert.IsTrue(backupKept, "the game's own stays the original");
        Assert.IsTrue(bed.Holds(Dlss, GameDlss) && !bed.Exists(LayerDisk.Backup(Dlss)));
        Assert.AreEqual("", bed.Superseded(Dlss));
        Assert.AreEqual($"{Dlssg} update", await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task The_take_over_is_said_in_the_preview_with_the_updates_version()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Update(PlanBeds.Place(Dlss, new TestPe().WithVersion(new VersionBlock("310.4.0")).ToBytes())), Ct);

        IReadOnlyList<string> lines = await bed.PreviewLinesAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);

        Assert.Contains("nvngx_dlss.dll: replaces the DLSS update's 310.4.0; uninstalling puts the game's own back", lines);
    }

    [TestMethod]
    public async Task The_take_over_of_a_build_with_no_version_names_the_file()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        IReadOnlyList<string> lines = await bed.PreviewLinesAsync(bed.Route(PlanBeds.Place(Dlss, RouteDlss)), Ct);

        Assert.Contains("nvngx_dlss.dll: replaces the DLSS update's nvngx_dlss.dll; uninstalling puts the game's own back", lines);
        Assert.DoesNotContain("nvngx_dlssg.dll: replaces", string.Join("|", lines), "the update's other runtime stays its own");
    }
}
