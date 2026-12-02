using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>An update cancelled during its transaction (dlss-updates.md, "Update, one game", step 8): the game rolled back whole.</summary>
[TestClass]
public sealed class UpdateCancelTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_cancel_during_the_transaction_rolls_the_game_back()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        TreeSnapshot before = bed.Folder();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => CancelledAsync(bed, cancel));

        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
        Assert.AreEqual("3.5.0", await bed.VersionAsync("nvngx_dlssg.dll"));
        before.AssertSame(bed.Folder(), RecordNames.InstallRecord);
    }

    // An update cancelled by cancel as the transaction reaches its second step.
    private static Task<DlssUpdateOutcome> CancelledAsync(UpdateBed bed, CancellationTokenSource cancel) =>
        bed.UpdateAsync(new() { Progress = new CancelAtSecond(cancel), Cancellation = cancel.Token });

    // Cancels the update as the transaction reaches its second step.
    private sealed class CancelAtSecond(CancellationTokenSource cancel) : IProgress<InstallProgress>
    {
        public void Report(InstallProgress value)
        {
            if (value.Step == 2)
            {
                cancel.Cancel();
            }
        }
    }
}
