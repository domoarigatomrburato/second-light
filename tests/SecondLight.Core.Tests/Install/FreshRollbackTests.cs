using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>A fresh install's rollback, which runs as its removal: what it leaves on the record says it is incomplete.</summary>
[TestClass]
public sealed class FreshRollbackTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_fresh_installs_rollback_keeping_an_entry_outside_the_game_folder_is_incomplete()
    {
        using TransactionBed bed = new(GameFolders.Empty);
        using GameTree elsewhere = UninstallRefusalTests.RecordedThroughLink(bed, RecordState.Installing);

        InstallOutcome? recovered = await bed.RecoverAsync(Ct);

        Assert.AreEqual(FailureOutcome.RollbackIncomplete, (recovered as InstallFailed)?.Note.Outcome);
        Assert.IsTrue(await KeepsTheLinkedEntryAsync(bed, Ct));
        Assert.IsTrue(File.Exists(elsewhere.PathOf("a.dll")));
    }

    // The record stays a rollback part way, still naming the entry through the link.
    private static async Task<bool> KeepsTheLinkedEntryAsync(TransactionBed bed, CancellationToken cancellationToken) =>
        await bed.RecordAsync(cancellationToken) is { State: RecordState.Removing, RollingBack: true, Entries: [{ Path: "Link/a.dll" }] };
}
