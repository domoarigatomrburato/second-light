using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The DLSS update's layer taken back at the paths asked (dlss-updates.md, "Restore original"): the rest of the layer, inside the
/// game folder or leading outside it, stays on the record as it is.
/// </summary>
[TestClass]
public sealed class LayerRestorePathTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Only_the_paths_asked_are_taken_back_the_rest_of_the_layer_kept()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);

        TakeBackOutcome taken = await TakeBackPathsAsync(bed, Dlssg);

        Assert.IsInstanceOfType<InstallCommitted>(taken.Outcome);
        Assert.IsTrue(bed.Holds(Dlssg, GameDlssg) && bed.Holds(Dlss, NvidiaDlss));
        Assert.AreEqual($"{Dlss} update", await bed.LayersAsync(Ct));
    }

    [TestMethod]
    public async Task An_entry_outside_the_game_folder_of_a_family_not_asked_stays_on_the_record()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        using GameTree elsewhere = new("Elsewhere");
        await PlantOutsideAsync(bed, elsewhere, "nvngx_dlssg.dll", Ct);

        _ = await bed.RestoredLayerAsync(Ct, Dlss);

        Assert.Contains("Link/nvngx_dlssg.dll update", await bed.LayersAsync(Ct));
        Assert.IsTrue(File.Exists(elsewhere.PathOf("nvngx_dlssg.dll")));
    }

    // The update's layer taken back at the paths asked, through install's taking back over the record as the restore finishes it.
    private async Task<TakeBackOutcome> TakeBackPathsAsync(TransactionBed bed, params string[] paths)
    {
        string installFolder = bed.Tree.PathOf(bed.InstallFolder);
        FinishedRecord finished = await bed.Transaction().FinishedRecordAsync(bed.Tree.Root, installFolder, "1.0.0-test", await bed.Records().FindAsync(installFolder, Ct), Ct);
        return await bed.TakeBack().TakeBackAsync(installFolder, "1.0.0-test", finished, PlanKind.TakeBack(RecordLayer.DlssUpdate, "cancelled"), PlacedEntries.Of(finished.Recorded, RecordLayer.DlssUpdate), paths, Ct);
    }

    // An entry of the update named Link/<name>, Link leading outside the game folder to elsewhere, which holds the file.
    private static async Task PlantOutsideAsync(TransactionBed bed, GameTree elsewhere, string name, CancellationToken cancellationToken)
    {
        TestFiles.Plant(elsewhere.PathOf(name), "theirs");
        TestFiles.LinkOrSkip(bed.Tree.PathOf("Link"), elsewhere.Root);
        InstallRecord installed = await bed.RecordAsync(cancellationToken);
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { Entries = [.. installed.Entries, Recorded.Ours("Link/" + name) with { Layer = RecordLayer.DlssUpdate }] }, DiskSeam.Real, cancellationToken);
    }
}
