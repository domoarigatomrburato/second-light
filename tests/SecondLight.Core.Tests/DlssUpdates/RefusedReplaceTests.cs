using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Install;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// A change Windows refuses for another reason than a held file (dlss-updates.md, "Update, one game", step 8): the transaction's
/// note names the file and Windows' reason, and the update says it in its own words. Windows refuses such a change only in ways
/// no test can stage on every host, so the disk refuses it here.
/// </summary>
[TestClass]
public sealed class RefusedReplaceTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_refused_replace_rolls_back_whole_and_names_the_file_and_the_reason()
    {
        using TransactionBed bed = UpdateLayerBed.New();

        InstallFailed failed = await RefusedAsync(bed, UpdateLayerBed.Dlssg);

        Assert.AreEqual(new FailureCause(Path: bed.Tree.PathOf(UpdateLayerBed.Dlssg), Reason: "The media is write protected."), failed.Note.Cause);
        Assert.AreEqual(
            new DlssRefusal(DlssRefusalKind.ReadOnly, "Windows refused to replace Binaries/Win64/nvngx_dlssg.dll (The media is write protected.). Nothing was changed. Close the game and its launcher; a read-only file needs its attribute cleared."),
            DlssJobParts.Failure(failed, bed.Tree.Root, "DlssUpdateReplaceRefused"));
    }

    // The update of both runtimes while the disk refuses the first rename onto the file at relative: its failure.
    private async Task<InstallFailed> RefusedAsync(TransactionBed bed, string relative)
    {
        bed.Seam = RefusingOnce(bed.Tree.PathOf(relative));
        InstallOutcome outcome = await bed.InstallAsync(bed.UpdateBoth(), testContext.CancellationToken);
        return (InstallFailed)outcome;
    }

    // The disk, refusing the first rename onto the file at full as a write-protected drive would.
    private static DiskSeam RefusingOnce(string full)
    {
        int refused = 0;
        return SimulatedCrashDisk.Seam with
        {
            Move = (from, to) =>
            {
                if (string.Equals(Path.GetFullPath(to), Path.GetFullPath(full), StringComparison.OrdinalIgnoreCase) && Interlocked.Exchange(ref refused, 1) == 0)
                {
                    throw new IOException("The media is write protected.");
                }

                SimulatedCrashDisk.Seam.Move(from, to);
            },
        };
    }
}
