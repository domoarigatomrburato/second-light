using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>Restore original as a layer's taking back (install.md, "Layers"): its record refusals and failure notes are the uninstall's.</summary>
[TestClass]
public sealed class TakeBackWordingTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_take_back_over_a_removal_left_part_way_is_refused_in_the_uninstall_s_words()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        await LeftRemovingAsync(bed, Ct);

        DlssRestoreOutcome outcome = await bed.RestoreLayerAsync(Ct, Dlss);

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Record, new UninstallRefused(UninstallRefusal.RemovalUnfinished).Text), outcome.Refusal);
        Assert.DoesNotContain("install again", outcome.Refusal?.Text ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    public async Task A_take_back_that_fails_keeps_an_uninstall_s_note()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Steps = DiskFullPoints.At(2);

        DlssRestoreOutcome outcome = await bed.RestoreLayerAsync(Ct, Dlss);

        FailureNote note = bed.Note ?? throw new AssertFailedException($"no note was kept; the restore ended as {outcome}");
        Assert.AreEqual(DlssRefusalKind.Space, outcome.Refusal?.Kind, outcome.Refusal?.Text);
        Assert.AreEqual(FailureOperation.Uninstall, note.Operation);
        Assert.DoesNotContain("install again", note.Text, StringComparison.OrdinalIgnoreCase);
    }

    // The record left as a removal part way that cannot be finished now: another program holds the updated runtime.
    private static async Task LeftRemovingAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        InstallRecord installed = await bed.RecordAsync(cancellationToken);
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { State = RecordState.Removing }, DiskSeam.Real, cancellationToken);
        HeldPaths holds = new();
        bed.Seam = holds.Seam;
        holds.Hold(bed.Tree.PathOf(Dlss));
    }
}
