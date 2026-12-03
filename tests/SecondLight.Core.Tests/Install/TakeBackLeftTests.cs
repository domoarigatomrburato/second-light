using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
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

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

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

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(finished is { Left: 1, Complete: false }, finished.Message);
        Assert.Contains($"could not remove: {RouteDxgi} (in use - is the game or its launcher still running?)", finished.Lines);
        Assert.DoesNotContain($"removed: {RouteDxgi}", finished.Lines);
        Assert.AreEqual(3, bed.Attempts(), "the per-game state stays while anything is left");
    }

    [TestMethod]
    public async Task An_entry_of_the_DLSS_5_install_outside_the_game_folder_is_said_and_dropped_and_the_updates_kept()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        using GameTree elsewhere = new("Elsewhere");
        await PlantOutsideAsync(bed, elsewhere, Recorded.Ours("Link/a.dll"), RecordLayer.DlssUpdate, Ct);

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        Assert.Contains("ignored: Link/a.dll: outside the game folder", finished.Lines);
        await AssertDroppedWithItsLayerAsync(bed, elsewhere, "a.dll");
    }

    [TestMethod]
    public async Task A_runtime_of_the_update_outside_the_game_folder_is_dropped_with_it_and_the_DLSS_5_installs_kept()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        using GameTree elsewhere = new("Elsewhere");
        await PlantOutsideAsync(bed, elsewhere, Recorded.Swapped("Link/nvngx_dlssg.dll") with { Layer = RecordLayer.DlssUpdate }, RecordLayer.Dlss5, Ct);

        _ = await bed.RestoredLayerAsync(Ct);

        await AssertDroppedWithItsLayerAsync(bed, elsewhere, "nvngx_dlssg.dll");
    }

    // Link/<taken>, the layer's taken back, dropped from the record; Link/b.dll, the other layer's, carried as it is; neither file touched.
    private static async Task AssertDroppedWithItsLayerAsync(TransactionBed bed, GameTree elsewhere, string taken)
    {
        string layers = await bed.LayersAsync(CancellationToken.None);
        Assert.Contains("Link/b.dll", layers, "the other layer's entry is carried as it is");
        Assert.DoesNotContain("Link/" + taken, layers);
        Assert.IsTrue(File.Exists(elsewhere.PathOf(taken)) && File.Exists(elsewhere.PathOf("b.dll")));
    }

    private static async Task<bool> ReleasesTheLayerAsync(TransactionBed bed, CancellationToken cancellationToken) =>
        await bed.RecordAsync(cancellationToken) is { Releasing.Registrations: [{ Layer: RegisteredLayer.VulkanLayer64 }] };

    // The record with the entry taken back and Link/b.dll of the other layer under Link, which leads outside the game folder to
    // `elsewhere`, holding both files.
    private static async Task PlantOutsideAsync(TransactionBed bed, GameTree elsewhere, RecordEntry taken, RecordLayer other, CancellationToken cancellationToken)
    {
        TestFiles.Plant(elsewhere.PathOf(Path.GetFileName(taken.Path)), "theirs");
        TestFiles.Plant(elsewhere.PathOf("b.dll"), "theirs");
        _ = Directory.CreateSymbolicLink(bed.Tree.PathOf("Link"), elsewhere.Root);
        InstallRecord installed = await bed.RecordAsync(cancellationToken);
        RecordEntry[] outside = [taken, Recorded.Ours("Link/b.dll") with { Layer = other }];
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { Entries = [.. installed.Entries, .. outside] }, DiskSeam.Real, cancellationToken);
    }
}
