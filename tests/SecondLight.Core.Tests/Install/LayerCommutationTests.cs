using SecondLight.Core.Install;
using SecondLight.Core.Records;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The two layers of one record commute (install.md, "Layers"): a route install R with a config edit, a registration and a
/// graphics preference, and the DLSS update U, each taken back while the other stays, leave the folder, the places outside it
/// and the record as the other alone does.
/// </summary>
[TestClass]
public sealed class LayerCommutationTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_route_then_the_update_then_the_route_taken_back_is_the_update_alone()
    {
        using TransactionBed alone = New();
        _ = await alone.CommitAsync(alone.UpdateBoth(), Ct);
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(), Ct);
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        UninstallFinished finished = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        await bed.AssertSameAsync(alone, "R, U, R taken back", Ct);
        Assert.IsFalse(bed.HasFolder("Binaries/Win64/reshade-shaders"), "the folder R created goes with it");
        Assert.IsTrue(finished.Complete, finished.Message);
    }

    [TestMethod]
    public async Task The_route_then_the_update_then_the_update_taken_back_is_the_route_alone()
    {
        using TransactionBed alone = New();
        _ = await alone.CommitAsync(alone.Route(), Ct);
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(), Ct);
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct);

        await bed.AssertSameAsync(alone, "R, U, U taken back", Ct);
    }

    [TestMethod]
    public async Task The_update_then_the_route_then_the_route_taken_back_is_the_update_alone()
    {
        using TransactionBed alone = New();
        _ = await alone.CommitAsync(alone.UpdateBoth(), Ct);
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);
        _ = await bed.CommitAsync(bed.Route(), Ct);

        _ = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);

        await bed.AssertSameAsync(alone, "U, R, R taken back", Ct);
    }

    [TestMethod]
    public async Task Each_layer_taken_back_last_leaves_the_folder_as_it_was_and_no_record()
    {
        using TransactionBed untouched = New();
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(), Ct);
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        _ = await bed.TookBackAsync(RecordLayer.Dlss5, Ct);
        _ = await bed.TookBackAsync(RecordLayer.DlssUpdate, Ct);

        await bed.AssertSameAsync(untouched, "both taken back", Ct);
        Assert.IsNull(await bed.FindAsync(Ct));
    }
}
