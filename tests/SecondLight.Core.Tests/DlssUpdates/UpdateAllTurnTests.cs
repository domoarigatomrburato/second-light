using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// Each game's turn in update all (dlss-updates.md, "Update all"): every guard applies again at that moment, and a cancellation
/// rolls the game in progress back, starts no other and says which were done.
/// </summary>
[TestClass]
public sealed class UpdateAllTurnTests(TestContext testContext)
{
    private static readonly string[] _alphaGolf = ["Alpha", "Golf"];

    [TestMethod]
    public async Task A_game_current_by_its_turn_ends_with_nothing_and_is_not_counted()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        IProgress<DlssUpdateAllProgress> golfMadeCurrent = Passes.AfterTurn("Alpha", () =>
        {
            File.WriteAllBytes(library.Bed.PathOf("Golf/Storage/nvngx_dlss.dll"), Dll("310.9.1"));
            File.WriteAllBytes(library.Bed.PathOf("Golf/Engine/Binaries/Win64/nvngx_dlss.dll"), Dll("310.9.1"));
        });

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf, golfMadeCurrent);

        Assert.AreEqual("Alpha Updated|Golf Nothing", Passes.Results(outcome));
        Assert.AreEqual("dlss: 1 updated", outcome.Summary);
    }

    [TestMethod]
    public async Task A_game_started_after_the_listing_is_refused_at_its_turn_and_counted_as_failed()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf, Passes.AfterTurn("Alpha", () => library.Start("Golf")));

        Assert.AreEqual("Alpha Updated|Golf Failed", Passes.Results(outcome));
        Assert.AreEqual("Alpha: 2 replaced|Golf: Running", Passes.Ends(outcome));
        Assert.AreEqual("dlss: 1 updated, 1 failed - Golf", outcome.Summary);
        golf.AssertSame(library.Folder("Golf"));
    }

    [TestMethod]
    public async Task A_game_whose_turn_fails_before_its_transaction_is_counted_as_failed_and_the_next_goes_on()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        TreeSnapshot alpha = library.Folder("Alpha");
        library.AccessFails("Alpha");

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf);

        Assert.AreEqual("Alpha Failed|Golf Updated", Passes.Results(outcome));
        Assert.AreEqual("dlss: 1 updated, 1 failed - Alpha", outcome.Summary);
        StringAssert.Contains(Passes.Said(outcome), "is denied", StringComparison.Ordinal);
        alpha.AssertSame(library.Folder("Alpha"));
    }

    [TestMethod]
    public async Task A_failure_before_its_transaction_is_worded_as_the_update_by_hand_words_it()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        library.AccessFails("Alpha");

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf);

        DlssRefusal failed = outcome.Games[0].Outcome.Refusal!;
        Assert.AreEqual(DlssRefusalKind.ReadOnly, failed.Kind);
        StringAssert.StartsWith(failed.Text, "The install stopped on an unexpected error: Access to the path ", StringComparison.Ordinal);
        StringAssert.EndsWith(failed.Text, " is denied. Nothing was changed.", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_job_lock_refused_between_two_games_stops_the_pass_and_says_which_were_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        TreeSnapshot golf = library.Folder("Golf");
        DlssUpdateAllStoppedException stopped = await library.LockRefusedAfterAsync(_alphaGolf, "Alpha");

        Assert.IsInstanceOfType<JobLockRefusedException>(stopped.InnerException);
        Assert.AreEqual("Alpha Updated", Passes.Results(stopped.Done));
        golf.AssertSame(library.Folder("Golf"));
    }

    [TestMethod]
    public async Task A_cancel_between_two_games_starts_no_other_and_says_which_were_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllCancelledException cancelled = await library.CancelledAsync(_alphaGolf, cancel => Passes.AfterTurn("Alpha", cancel.Cancel));

        Assert.AreEqual("Alpha Updated", Passes.Results(cancelled.Done));
        golf.AssertSame(library.Folder("Golf"));
    }

    [TestMethod]
    public async Task A_cancel_during_a_game_rolls_it_back_and_says_which_were_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllCancelledException cancelled = await library.CancelledAsync(_alphaGolf, cancel => Passes.AtStep("Golf", 2, cancel.Cancel));

        Assert.AreEqual("Alpha Updated", Passes.Results(cancelled.Done));
        Assert.AreEqual("3.7.20", await library.VersionAsync("Golf/Storage/nvngx_dlss.dll"));
        golf.AssertSame(library.Folder("Golf"), "second-light.json");
    }

    [TestMethod]
    public async Task A_cancel_before_the_pass_starts_says_nothing_was_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        DlssUpdateAllCancelledException cancelled = await Assert.ThrowsAsync<DlssUpdateAllCancelledException>(() => library.UpdateAllAsync(_alphaGolf, cancellation: cancel.Token));

        Assert.IsEmpty(cancelled.Done.Games);
    }
}
