using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A take-back crashed at any of its writes, then recovered (install.md, "Layers"): it committed whole or rolled back whole, so the
/// folder, the places outside it and the record are as before it or as after it ran uninterrupted; never a record half taken back.
/// </summary>
[TestClass]
public sealed class LayerCrashTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)] // Two installed beds, a crashed take-back and a recovery per write of the take-back.
    [DataRow(RecordLayer.Dlss5, true, DisplayName = "the route taken back from under the update")]
    [DataRow(RecordLayer.DlssUpdate, true, DisplayName = "the update taken back from over the route")]
    [DataRow(RecordLayer.DlssUpdate, false, DisplayName = "the update taken back alone, the record deleted")]
    public async Task A_crash_at_any_write_of_a_take_back_is_recovered_to_the_record_as_it_was_or_as_taken_back(RecordLayer layer, bool route)
    {
        using TransactionBed uninterrupted = await InstalledAsync(route, Ct);
        int changes = await CrashReplays.ChangesAsync(uninterrupted, async () => _ = await uninterrupted.TookBackAsync(layer, Ct));
        Assert.IsGreaterThan(2, changes);
        for (int survives = 0; survives < changes; survives++)
        {
            await ReplayAsync(uninterrupted, layer, route, survives, Ct);
        }
    }

    private static async Task ReplayAsync(TransactionBed uninterrupted, RecordLayer layer, bool route, int survives, CancellationToken cancellationToken)
    {
        using TransactionBed before = await InstalledAsync(route, cancellationToken);
        using TransactionBed bed = await InstalledAsync(route, cancellationToken);
        bed.Steps = CrashPoints.After(survives);
        try
        {
            _ = await bed.TakeBackAsync(layer, cancellationToken);
        }
        catch (SimulatedCrash)
        {
            // The process ended at the crash: what comes after the commit is the next run's.
        }

        bool committed = await bed.FindAsync(cancellationToken) is not { Record: { } record } || (record.State == RecordState.Installed && !Holds(record, layer));

        bed.Steps = NoWriteSteps.Instance;
        _ = await bed.RecoverAsync(cancellationToken);

        await bed.AssertSameAsync(committed ? uninterrupted : before, $"crash after {survives} writes, {(committed ? "committed" : "rolled back")}", cancellationToken);
    }

    // Whether the record still holds the layer: an entry of it in place, or for the DLSS 5 install its replay.
    private static bool Holds(InstallRecord record, RecordLayer layer) =>
        layer == RecordLayer.Dlss5 ? !InstallReplay.Read(record).None : record.Placed.Any(entry => entry.Layer == layer);

    // The route install when route says so, then the update of both runtimes.
    private static async Task<TransactionBed> InstalledAsync(bool route, CancellationToken cancellationToken)
    {
        TransactionBed bed = New();
        if (route)
        {
            _ = await bed.CommitAsync(bed.Route(), cancellationToken);
        }

        _ = await bed.CommitAsync(bed.UpdateBoth(), cancellationToken);
        return bed;
    }
}
