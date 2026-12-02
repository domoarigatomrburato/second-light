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
    [Timeout(60_000, CooperativeCancellation = true)] // An installed bed, a crashed take-back and a recovery per write of the take-back.
    [DataRow(RecordLayer.Dlss5, true, DisplayName = "the route taken back from under the update")]
    [DataRow(RecordLayer.DlssUpdate, true, DisplayName = "the update taken back from over the route")]
    [DataRow(RecordLayer.DlssUpdate, false, DisplayName = "the update taken back alone, the record deleted")]
    public async Task A_crash_at_any_write_of_a_take_back_is_recovered_to_the_record_as_it_was_or_as_taken_back(RecordLayer layer, bool route)
    {
        using TransactionBed before = await InstalledAsync(route, Ct);
        using TransactionBed uninterrupted = await InstalledAsync(route, Ct);
        int changes = await CrashReplays.ChangesAsync(uninterrupted, async () => _ = await uninterrupted.TookBackAsync(layer, Ct));
        Assert.IsGreaterThan(2, changes);
        for (int survives = 0; survives < changes; survives++)
        {
            await ReplayAsync(before, uninterrupted, layer, route, survives, Ct);
        }
    }

    [TestMethod]
    public async Task A_crash_after_the_commit_of_the_DLSS_5_install_taken_back_leaves_its_leftovers_named_and_recovery_removes_them()
    {
        using TransactionBed bed = await InstalledAsync(route: true, Ct);
        bed.Plant("Binaries/Win64/ReShade.log");
        bed.SetAttempts();
        InstallRecord crashed = await CrashedAfterCommitAsync(bed, Ct);

        bed.Steps = NoWriteSteps.Instance;
        _ = await bed.RecoverAsync(Ct);

        Assert.AreSequenceEqual(["Binaries/Win64/reshade-shaders"], crashed.Releasing?.Leftovers?.CreatedFolders ?? [], "the commit's save names what is left");
        Assert.IsFalse(bed.HasFolder("Binaries/Win64/reshade-shaders") || bed.Exists("Binaries/Win64/ReShade.log"));
        Assert.AreEqual(0, bed.Attempts(), "the per-game state is dropped");
        Assert.IsNull((await bed.RecordAsync(Ct)).Releasing);
    }

    // The DLSS 5 install taken back on the bed, crashed right after the save that commits it (found on a twin that runs it whole).
    private static async Task<InstallRecord> CrashedAfterCommitAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        CommitWatch watch = new();
        using (TransactionBed twin = await InstalledAsync(route: true, cancellationToken))
        {
            twin.Steps = watch;
            _ = await twin.TookBackAsync(RecordLayer.Dlss5, cancellationToken);
            watch.Before(new(WriteKind.SaveRecord, "the run's end"));
        }

        bed.Steps = CrashPoints.After(watch.Commit);
        _ = await bed.TakeBackAsync(RecordLayer.Dlss5, cancellationToken);
        return await bed.RecordAsync(cancellationToken);
    }

    private static async Task ReplayAsync(TransactionBed before, TransactionBed uninterrupted, RecordLayer layer, bool route, int survives, CancellationToken cancellationToken)
    {
        using TransactionBed bed = await InstalledAsync(route, cancellationToken);
        bed.Steps = CrashPoints.After(survives);
        _ = await bed.TakeBackAsync(layer, cancellationToken);
        bool committed = await bed.FindAsync(cancellationToken) is not { Record: { } record } || (record.State == RecordState.Installed && !Holds(record, layer));

        bed.Steps = NoWriteSteps.Instance;
        _ = await bed.RecoverAsync(cancellationToken);

        await bed.AssertSameAsync(committed ? uninterrupted : before, $"crash after {survives} writes, {(committed ? "committed" : "rolled back")}", cancellationToken);
    }

    // Whether the record still holds the layer: an entry of it in place, or for the DLSS 5 install its replay (a committed take-back
    // still names the install's outside changes and leftovers in its release slot, so HoldsDlss5 would say yes).
    private static bool Holds(InstallRecord record, RecordLayer layer) =>
        layer == RecordLayer.Dlss5 ? !InstallReplay.Read(record).None : record.Placed.Any(entry => entry.Layer == layer);
}
