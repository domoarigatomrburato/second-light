using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>A layer's taking back as an uninstall (install.md, "Layers"): its refusals and failures are worded as the uninstall's.</summary>
[TestClass]
public sealed class TakeBackWordingTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_take_back_over_a_removal_left_part_way_is_refused_in_the_uninstall_s_words()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        InstallRecord installed = await bed.RecordAsync(Ct);
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), installed with { State = RecordState.Removing }, Ct);

        UninstallOutcome outcome = await bed.TakeBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        Assert.IsTrue(outcome is UninstallRefused { Reason: UninstallRefusal.RemovalUnfinished }, outcome.ToString());
        Assert.DoesNotContain("install again", ((UninstallRefused)outcome).Text, StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    public async Task A_take_back_that_fails_keeps_an_uninstall_s_note()
    {
        using TransactionBed bed = await InstalledAsync(route: false, Ct);
        bed.Steps = DiskFullPoints.At(2);

        UninstallOutcome outcome = await bed.TakeBackAsync(RecordLayer.DlssUpdate, Ct, Dlss);

        FailureNote note = (outcome as UninstallFailed)?.Note ?? throw new AssertFailedException($"the take-back ended as {outcome}");
        Assert.AreEqual(FailureOperation.Uninstall, note.Operation);
        Assert.DoesNotContain("install again", note.Text, StringComparison.OrdinalIgnoreCase);
        Assert.AreEqual(note.Text, bed.Note?.Text, "the note is kept");
    }
}
