using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.SharedBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A layer's taking back that cannot finish everything, or meets what it never follows (install.md, "Layers"): it says what it
/// left as the uninstall says it, and keeps the per-game state while anything is left.
/// </summary>
[TestClass]
public sealed class TakeBackLeftTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_layer_registration_that_cannot_be_undone_stays_on_the_record_which_holds_no_DLSS_5_install()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        _ = bed.User().RefuseWrites(VulkanKey);
        bed.SetAttempts();

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.IsTrue(finished is { OutsideKept: true, Complete: false }, finished.Message);
        Assert.AreEqual(3, bed.Attempts(), "the per-game state stays while anything is left");
        Assert.IsTrue(await ReleasesTheLayerAsync(bed, Ct), "the record keeps the registration to release");
        Assert.IsFalse(InstallReplay.HoldsDlss5(await bed.FindAsync(Ct)), "no DLSS 5 install is left: the game shows none, the version check compares none");
        Assert.AreEqual($"{Dlss} update|{Dlssg} update", await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task A_file_another_program_holds_is_said_and_left_and_the_state_stays()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        bed.HoldAtCommit(RouteDxgi);
        bed.SetAttempts();

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        Assert.IsTrue(finished is { Left: 1, Complete: false }, finished.Message);
        Assert.Contains($"could not remove: {RouteDxgi} (in use - is the game or its launcher still running?)", finished.Lines);
        Assert.DoesNotContain($"removed: {RouteDxgi}", finished.Lines);
        Assert.AreEqual(3, bed.Attempts(), "the per-game state stays while anything is left");
    }

    [TestMethod]
    [DataRow(RecordLayer.Dlss5, RecordLayer.DlssUpdate, DisplayName = "the DLSS 5 install taken back, the update's entry kept")]
    [DataRow(RecordLayer.DlssUpdate, RecordLayer.Dlss5, DisplayName = "the update taken back, the DLSS 5 install's entry kept")]
    public async Task An_entry_outside_the_game_folder_is_said_and_dropped_with_its_layer_and_kept_with_the_other(RecordLayer layer, RecordLayer other)
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        using GameTree elsewhere = new("Elsewhere");
        await PlantOutsideAsync(bed, elsewhere, layer, other, Ct);

        UninstallFinished finished = await bed.TookBackAsync(layer, Ct);

        Assert.Contains("ignored: Link/a.dll: outside the game folder", finished.Lines);
        Assert.Contains("Link/b.dll", await bed.LayersAsync(Ct), "the other layer's entry is carried as it is");
        Assert.DoesNotContain("Link/a.dll", await bed.LayersAsync(Ct));
        Assert.IsTrue(File.Exists(elsewhere.PathOf("a.dll")) && File.Exists(elsewhere.PathOf("b.dll")));
    }

    private static async Task<bool> ReleasesTheLayerAsync(TransactionBed bed, CancellationToken cancellationToken) =>
        await bed.RecordAsync(cancellationToken) is { Releasing.Registrations: [{ Layer: RegisteredLayer.VulkanLayer64 }] };

    // The record with an entry of each layer under Link, which leads outside the game folder to `elsewhere`, holding both files.
    private static async Task PlantOutsideAsync(TransactionBed bed, GameTree elsewhere, RecordLayer layer, RecordLayer other, CancellationToken cancellationToken)
    {
        TestFiles.Plant(elsewhere.PathOf("a.dll"), "theirs");
        TestFiles.Plant(elsewhere.PathOf("b.dll"), "theirs");
        _ = Directory.CreateSymbolicLink(bed.Tree.PathOf("Link"), elsewhere.Root);
        InstallRecord installed = await bed.RecordAsync(cancellationToken);
        RecordEntry[] outside = [Recorded.Ours("Link/a.dll") with { Layer = layer }, Recorded.Ours("Link/b.dll") with { Layer = other }];
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { Entries = [.. installed.Entries, .. outside] }, cancellationToken);
    }
}
