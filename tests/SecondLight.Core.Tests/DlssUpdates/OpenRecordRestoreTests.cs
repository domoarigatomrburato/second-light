using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.State;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// Restore original over a record a crash left open (dlss-updates.md, "Restore original"): the open transaction is finished first,
/// and the rows are those of the record it leaves. A crash comes only through the transaction's write points, so the restore runs
/// on a transaction bed.
/// </summary>
[TestClass]
public sealed class OpenRecordRestoreTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_update_a_crash_left_open_is_rolled_back_first_so_there_is_nothing_to_restore()
    {
        using TransactionBed bed = UpdateLayerBed.New();
        TreeSnapshot before = bed.Snapshot();
        await bed.CrashUpdateAsync(Ct);

        DlssRestoreOutcome outcome = await bed.RestoreAsync(Ct);

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Nothing, "No runtime of this game was updated here, so there is no original to put back."), outcome.Refusal);
        Assert.IsEmpty(outcome.Restored);
        Assert.IsNull(before.Difference(bed.Snapshot()));
    }

    [TestMethod]
    public async Task A_record_left_open_is_not_finished_while_the_game_runs()
    {
        using TransactionBed bed = UpdateLayerBed.New();
        await bed.CrashUpdateAsync(Ct);
        _ = bed.Processes.Run(bed.Tree.PathOf(UpdateLayerBed.Program));

        DlssRestoreOutcome outcome = await bed.RestoreAsync(Ct);

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Running, "Game.exe is running from this game's folder. Close it first."), outcome.Refusal);
        Assert.AreEqual(InstallState.Installing, (await bed.FindAsync(Ct))?.State);
    }

    [TestMethod]
    public async Task A_game_started_after_the_restore_s_own_check_still_leaves_the_record_open()
    {
        using TransactionBed bed = UpdateLayerBed.New();
        await bed.CrashUpdateAsync(Ct);
        _ = bed.Processes.RunAtListing(2, bed.Tree.PathOf(UpdateLayerBed.Program));

        DlssRestoreOutcome outcome = await bed.RestoreAsync(Ct);

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Running, "Game.exe is running from this game's folder. Close it first."), outcome.Refusal);
        Assert.AreEqual(InstallState.Installing, (await bed.FindAsync(Ct))?.State);
    }

    [TestMethod]
    public async Task A_restore_a_crash_left_open_is_rolled_back_first_then_restores_every_entry()
    {
        using TransactionBed bed = UpdateLayerBed.New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);
        await bed.CrashRestoreAsync(Ct);

        DlssRestoreOutcome outcome = await bed.RestoreAsync(Ct);

        Assert.IsNull(outcome.Refusal, outcome.Refusal?.Text);
        Assert.AreEqual(2, outcome.Restored.Count(row => row.Restored), outcome.Restored());
    }
}

/// <summary>The update and restore original on a transaction bed, cut short by a crash.</summary>
internal static class BedCrashes
{
    /// <summary>The update of both runtimes, cut short by a crash that leaves the record open.</summary>
    public static Task CrashUpdateAsync(this TransactionBed bed, CancellationToken cancellationToken) =>
        bed.CrashedAsync(() => bed.InstallAsync(bed.UpdateBoth(), cancellationToken), cancellationToken);

    /// <summary>Restore original, as install takes the update's layer back, cut short by a crash that leaves the record open.</summary>
    public static Task CrashRestoreAsync(this TransactionBed bed, CancellationToken cancellationToken) =>
        bed.CrashedAsync(() => bed.RestoreLayerAsync(cancellationToken), cancellationToken);

    // The job run while every write after the second crashes, its rollback too: the record is left open.
    private static async Task CrashedAsync<T>(this TransactionBed bed, Func<Task<T>> job, CancellationToken cancellationToken)
    {
        bed.Steps = CrashPoints.After(2);
        _ = await job();
        Assert.AreEqual(InstallState.Installing, (await bed.FindAsync(cancellationToken))?.State, "the crash left the record open");
    }

}

/// <summary>Restore original on a transaction bed.</summary>
internal static class BedRestores
{
    /// <summary>Restore original of every family on the bed's game, every write going ahead.</summary>
    public static Task<DlssRestoreOutcome> RestoreAsync(this TransactionBed bed, CancellationToken cancellationToken)
    {
        bed.Steps = NoWriteSteps.Instance;
        return bed.RestoreAsync(RuntimeFamilies.All, cancellationToken);
    }

    /// <summary>Restore original of <paramref name="families"/> on the bed's game, through the bed's steps.</summary>
    public static Task<DlssRestoreOutcome> RestoreAsync(this TransactionBed bed, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        GameEntry game = new() { Name = "Game", Folder = bed.Tree.Root, Source = GameSource.Steam, InstallFolder = bed.Tree.PathOf(bed.InstallFolder) };
        return new DlssRestore(Parts(bed)).RunAsync(game, families, cancellationToken);
    }

    // Install's pieces over the bed, as the service builds them over its seams.
    private static DlssJobParts Parts(TransactionBed bed) =>
        new(bed.Records(), new InstallRefusals(new FakeFolderAccess(), bed.Processes, FakeFreeSpace.OneDrive, bed.Log), bed.Transaction(), bed.TakeBack(), bed.Log, "1.0.0-test", bed.Processes, Settings(bed));

    // Settings no restore reads, beside the bed's game.
    private static SettingsStore Settings(TransactionBed bed) => new(bed.Tree.Root, TimeProvider.System, NullLogger<SettingsStore>.Instance);
}
