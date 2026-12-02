using SecondLight.Core.Install;
using SecondLight.Core.Records;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// Removing the DLSS 5 install from a record that holds the DLSS update's entries too (install.md, "Layers"): the route's layer
/// taken back by a transaction, reported as the uninstall reports it, the update's entries kept.
/// </summary>
[TestClass]
public sealed class Dlss5TakeBackTests(TestContext testContext)
{
    private const string Log = "Binaries/Win64/ReShade.log";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Its_report_reads_as_the_uninstall_of_the_route_alone()
    {
        using TransactionBed alone = New();
        _ = await alone.CommitAsync(alone.Route(), Ct);
        alone.Plant(Log);
        UninstallFinished uninstalled = await alone.UninstallFinishedAsync(Ct);
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        bed.Plant(Log);
        bed.SetAttempts();

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.AreEqual($"removed: {RouteDxgi}|removed: {RouteShader}|removed: {Log}|restored: Windows graphics setting for Game.exe", string.Join("|", finished.Lines));
        Assert.AreEqual(0, bed.Attempts(), "the per-game state is dropped");
        Assert.AreEqual(Sorted(uninstalled), Sorted(finished), "the same lines; the release goes in the record's order, the uninstall in reverse");
        Assert.AreEqual(uninstalled.Message, finished.Message);
        Assert.IsTrue(finished.Complete, finished.Message);
    }

    [TestMethod]
    public async Task A_running_game_refuses_it_as_the_uninstall_does()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        _ = bed.Processes.Run(bed.Tree.PathOf(Program));

        UninstallOutcome outcome = await bed.TakeBackAsync(RecordLayer.Dlss5, Ct);

        Assert.IsTrue(outcome is UninstallRefused { Reason: UninstallRefusal.GameRunning }, outcome.ToString());
        Assert.IsTrue(bed.Exists(RouteDxgi));
    }

    [TestMethod]
    public async Task An_open_record_is_recovered_first()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        InstallRecord installed = await bed.RecordAsync(Ct);
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { State = RecordState.Installing, Previous = installed }, Ct);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.IsTrue(finished.Recovered);
        Assert.AreEqual($"{Dlss} update|{Dlssg} update", await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task Nothing_of_the_DLSS_5_install_on_the_record_changes_nothing()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);
        string before = await bed.LayersAsync(Ct);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.AreEqual(0, finished.Removed);
        Assert.AreEqual(before, await bed.LayersAsync(Ct));
    }

    // The lines said, sorted and joined by |.
    private static string Sorted(UninstallFinished finished) => string.Join("|", finished.Lines.Order(StringComparer.Ordinal));

}
