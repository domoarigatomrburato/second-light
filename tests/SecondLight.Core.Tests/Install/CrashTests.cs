using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>A route switch cut short by a crash: the next transaction finishes what the record says was under way.</summary>
[TestClass]
public sealed class CrashTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_crash_between_the_two_commit_saves_is_finished_by_the_next_transaction()
    {
        using TransactionBed bed = await Switches.InstalledAsync(Ct);
        string held = await CrashAfterCommitAsync(bed, Ct);

        InstallCommitted next = await bed.CommitAsync(bed.Plan(RouteId.OptiScaler, new KeepEntry("dxgi.dll")), Ct);

        Assert.AreNotEqual("", held, "the crash came before the held files went");
        Assert.IsTrue(next.Recovered);
        Assert.AreEqual("", bed.HeldFiles());
    }

    [TestMethod]
    public async Task A_rollback_cut_short_by_a_crash_is_finished_by_the_next_transaction()
    {
        using TransactionBed bed = await Switches.InstalledAsync(Ct);
        InstallRecord x = await bed.RecordAsync(Ct);
        TreeSnapshot before = bed.Snapshot();
        await FailThenCrashAsync(bed, Ct);

        _ = await bed.RecoverAsync(Ct);

        Switches.AssertBackToX(before, bed, x, await bed.RecordAsync(Ct));
    }

    [TestMethod]
    public async Task A_fresh_installs_rollback_cut_short_by_a_crash_ends_as_the_uninterrupted_one_keeping_the_persons_log()
    {
        using TransactionBed uninterrupted = WithPersonsLog();
        using TransactionBed crashed = WithPersonsLog();
        TreeSnapshot beforeUninterrupted = uninterrupted.Snapshot();
        TreeSnapshot before = crashed.Snapshot();

        _ = await FailAtCommitAsync(uninterrupted, crashAfter: null, Ct);
        bool rollingBack = await FailAtCommitAsync(crashed, crashAfter: 2, Ct);
        _ = await crashed.RecoverAsync(Ct);

        Assert.IsTrue(rollingBack, "the crash came during the rollback, its record marked as one");
        beforeUninterrupted.AssertSame(uninterrupted.Snapshot());
        before.AssertSame(crashed.Snapshot());
        Assert.IsNull(await crashed.FindAsync(Ct));
    }

    [TestMethod]
    public async Task An_uninstall_over_a_fresh_installs_rollback_cut_short_by_a_crash_keeps_the_persons_log()
    {
        using TransactionBed bed = WithPersonsLog();
        TreeSnapshot before = bed.Snapshot();
        bool rollingBack = await FailAtCommitAsync(bed, crashAfter: 1, Ct);

        UninstallFinished finished = await bed.UninstallFinishedAsync(Ct);

        Assert.IsTrue(rollingBack, "the crash came right after the rollback's first save");
        Assert.IsTrue(finished.Complete);
        before.AssertSame(bed.Snapshot());
        Assert.IsNull(await bed.FindAsync(Ct));
    }

    // The person's ReShade.log in the install folder, as a ReShade of theirs left it: no install of ours ran the game.
    private static TransactionBed WithPersonsLog() => new(TreeFile.Bytes("ReShade.log", "the person's log"u8.ToArray()));

    /// <summary>
    /// A fresh install of two files with the drive filling at its commit, and a crash <paramref name="crashAfter"/> steps into its
    /// rollback when given; whether the record left is a rollback's.
    /// </summary>
    private static async Task<bool> FailAtCommitAsync(TransactionBed bed, int? crashAfter, CancellationToken cancellationToken)
    {
        InstallPlan plan = TwoFiles(bed);
        int commit = await bed.CommitStepAsync(plan, cancellationToken);
        bed.Steps = crashAfter is { } steps ? new BothSteps(CrashPoints.After(commit + steps), DiskFullPoints.At(commit)) : DiskFullPoints.At(commit);
        _ = await bed.InstallAsync(plan, cancellationToken);
        bed.Steps = NoWriteSteps.Instance;
        return await bed.FindAsync(cancellationToken) is { Record.RollingBack: true };
    }

    private static InstallPlan TwoFiles(TransactionBed bed) =>
        bed.Plan(RouteId.Native, PlanBeds.Place("dxgi.dll", GameFolders.Dll("ours")), PlanBeds.Place("a.addon64", GameFolders.Dll("add-on")));

    /// <summary>Installs Y with a crash right after its commit's first save; the held files left.</summary>
    private static async Task<string> CrashAfterCommitAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        InstallPlan y = Switches.Y(bed);
        bed.Steps = CrashPoints.After(await bed.CommitStepAsync(y, cancellationToken));
        _ = await bed.InstallAsync(y, cancellationToken);
        bed.Steps = NoWriteSteps.Instance;
        return bed.HeldFiles();
    }

    /// <summary>Installs Y with the drive filling at its commit, and a crash three steps into the rollback.</summary>
    private static async Task FailThenCrashAsync(TransactionBed bed, CancellationToken cancellationToken)
    {
        InstallPlan y = Switches.Y(bed);
        int commit = await bed.CommitStepAsync(y, cancellationToken);
        bed.Steps = new BothSteps(CrashPoints.After(commit + 3), DiskFullPoints.At(commit));
        _ = await bed.InstallAsync(y, cancellationToken);
    }
}
