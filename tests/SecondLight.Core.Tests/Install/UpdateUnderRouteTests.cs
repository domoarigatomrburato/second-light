using SecondLight.Core.Install;
using SecondLight.Core.Records;
using static SecondLight.Core.Tests.Install.UpdateLayerBed;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// Installs over a record with no DLSS 5 install, or one whose replay is unknown (install.md, "Layers"): a route install over the
/// DLSS update alone is a fresh install that keeps the update's entries, and rolls back to it; the update carries an unknown
/// replay unread.
/// </summary>
[TestClass]
public sealed class UpdateUnderRouteTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_route_install_over_the_update_alone_is_fresh_and_keeps_the_updates_entries()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        InstallCommitted committed = await bed.CommitAsync(bed.Route(), Ct);

        InstallRecord record = await bed.RecordAsync(Ct);
        Assert.AreEqual($"{Dlss} update|{Dlssg} update|{RouteDxgi} dlss5|{RouteShader} dlss5", await bed.LayersAsync(Ct));
        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss) && bed.Holds(Dlssg, NvidiaDlssg));
        Assert.IsNull(record.Previous);
        Assert.DoesNotContain("replaced", string.Join("|", committed.Notes));
        Assert.IsNotNull(record.Replay());
    }

    [TestMethod]
    public async Task A_route_install_over_the_update_alone_that_fails_rolls_back_to_the_update()
    {
        using TransactionBed alone = New();
        _ = await alone.CommitAsync(alone.UpdateBoth(), Ct);
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        InstallFailed failed = await SharedSwitches.FailAtCommitAsync(bed, async cancellationToken =>
        {
            TransactionBed twin = New();
            _ = await twin.CommitAsync(twin.UpdateBoth(), cancellationToken);
            return twin;
        }, twin => twin.Route(), Ct);

        Assert.AreEqual(FailureOutcome.RolledBack, failed.Note.Outcome);
        await bed.AssertSameAsync(alone, "the route install rolled back", Ct);
    }

    [TestMethod]
    public async Task The_update_goes_ahead_over_an_unknown_replay_and_carries_it_unread()
    {
        using TransactionBed bed = New();
        _ = await bed.CommitAsync(bed.Route(), Ct);
        InstallRecord unknown = (await bed.RecordAsync(Ct)).WithUnknownReplay();
        await bed.Records().SaveAsync(bed.Tree.PathOf(bed.InstallFolder), unknown, Ct);

        _ = await bed.CommitAsync(bed.UpdateBoth(), Ct);

        InstallRecord record = await bed.RecordAsync(Ct);
        Assert.AreEqual(unknown.Route?.GetRawText(), record.Route?.GetRawText());
        Assert.AreEqual(unknown.Choices?.GetRawText(), record.Choices?.GetRawText());
        Assert.IsNotNull(InstallReplay.Read(record).Unknown);
        Assert.IsTrue(bed.Holds(Dlss, NvidiaDlss));
    }
}
