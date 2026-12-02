using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A record whose replay this version cannot read (install.md, "Reading it"): uninstall, recovery and rollback work from the rest
/// exactly as before, a failure note made meanwhile names no route, and an install over it, or over an open install that would roll
/// back to it, is refused, writing nothing, with the reason logged.
/// </summary>
[TestClass]
public sealed class UnknownReplayTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_uninstall_from_a_record_whose_replay_is_unknown_leaves_the_folder_as_before_the_install()
    {
        using TransactionBed bed = new(Switches.GameFiles);
        TreeSnapshot before = bed.Snapshot();
        _ = await bed.CommitAsync(Switches.X(bed), Ct);
        await bed.ForgetReplayAsync(previousToo: false, Ct);

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(finished.Complete);
        before.AssertSame(bed.Snapshot());
    }

    [TestMethod]
    public async Task An_uninstall_that_stops_on_a_record_whose_replay_is_unknown_keeps_a_note_naming_no_route()
    {
        using TransactionBed bed = new(Switches.GameFiles);
        _ = await bed.CommitAsync(Switches.X(bed), Ct);
        await bed.ForgetReplayAsync(previousToo: false, Ct);
        bed.Seam = ReplayBeds.LostDisk;

        UninstallFailed failed = await bed.UninstallAsAsync<UninstallFailed>(Ct);

        Assert.IsTrue(failed.Note is { Operation: FailureOperation.Uninstall, Route: null });
    }

    [TestMethod]
    public async Task An_install_over_a_record_whose_replay_is_unknown_is_refused_writes_nothing_and_logs_why()
    {
        using TransactionBed bed = new(Switches.GameFiles);
        _ = await bed.CommitAsync(Switches.X(bed), Ct);
        await bed.ForgetReplayAsync(previousToo: false, Ct);
        TreeSnapshot before = bed.Snapshot();

        InstallRefused refused = await bed.InstallAsAsync<InstallRefused>(Switches.Y(bed), Ct);

        Assert.IsTrue(refused is { Reason: InstallRefusal.ReplayUnknown, Text: ReplayBeds.Refusal });
        before.AssertSame(bed.Snapshot());
        Assert.Contains("the route cannot be read", bed.Log.LatestRecord.Message);
        Assert.Contains("an install over it is refused", bed.Log.LatestRecord.Message);
    }

    [TestMethod]
    public async Task An_install_over_an_open_one_whose_earlier_install_has_its_replay_unknown_is_refused_before_anything_is_written()
    {
        using TransactionBed bed = await Switches.InstalledAsync(Ct);
        await bed.OpenYAsync(Ct);
        await bed.ForgetReplayAsync(previousToo: true, Ct);
        TreeSnapshot before = bed.Snapshot();

        InstallRefused refused = await bed.InstallAsAsync<InstallRefused>(Switches.Y(bed), Ct);

        Assert.AreEqual(InstallRefusal.ReplayUnknown, refused.Reason);
        before.AssertSame(bed.Snapshot());
        Assert.Contains("the route cannot be read", bed.Log.LatestRecord.Message);
    }

    [TestMethod]
    public async Task An_open_install_whose_replay_is_unknown_is_rolled_back_exactly()
    {
        using TransactionBed bed = await Switches.InstalledAsync(Ct);
        InstallRecord x = await bed.RecordAsync(Ct);
        TreeSnapshot before = bed.Snapshot();
        await bed.OpenYAsync(Ct);
        await bed.ForgetReplayAsync(previousToo: true, Ct);

        InstallOutcome? recovered = await bed.RecoverAsync(Ct);

        Assert.IsNull(recovered);
        Assert.IsTrue(before.Change(bed.Snapshot()) is { Added: [], Removed: [], Changed: [RecordNames.InstallRecord] }, "the folder as X left it, but its record's replay");
        FullRecord.AssertSame(x.WithUnknownReplay(), await bed.RecordAsync(Ct));
    }
}

/// <summary>Records whose replay this version cannot read, as a later build may leave them, and what meets them.</summary>
internal static class ReplayBeds
{
    /// <summary>The refusal of an install over one, in the spec's words.</summary>
    public const string Refusal = "This folder was set up with a route or settings this version no longer knows: uninstall first, then install.";

    /// <summary>A disk on which the record can no longer be saved.</summary>
    public static DiskSeam LostDisk => SimulatedCrashDisk.Seam with { Replace = static (_, _) => throw new InvalidOperationException("the disk went away") };

    /// <summary>The folder's record rewritten with its replay unknown, and with the earlier install's too.</summary>
    public static async Task ForgetReplayAsync(this TransactionBed bed, bool previousToo, CancellationToken cancellationToken)
    {
        InstallRecord record = (await bed.RecordAsync(cancellationToken)).WithUnknownReplay();
        Recorded.Plant(bed.Tree.PathOf(bed.InstallFolder), previousToo && record.Previous is { } previous ? record with { Previous = previous.WithUnknownReplay() } : record);
    }

    /// <summary>Y installed over X, crashed half way: its record open, with X's as the earlier install.</summary>
    public static async Task OpenYAsync(this TransactionBed bed, CancellationToken cancellationToken)
    {
        bed.Steps = CrashPoints.After((await bed.MadeStepsAsync(Switches.Y(bed), cancellationToken)).Count / 2);
        _ = await bed.InstallAsync(Switches.Y(bed), cancellationToken);
        bed.Steps = NoWriteSteps.Instance;
        Assert.AreEqual(RecordState.Installing, (await bed.RecordAsync(cancellationToken)).State);
    }
}
