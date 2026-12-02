using SecondLight.Core.DlssUpdates;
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
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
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
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf, Passes.AfterTurn("Alpha", () => library.Start("Golf")));

        Assert.AreEqual("Alpha Updated|Golf Failed", Passes.Results(outcome));
        Assert.AreEqual("Alpha: 2 replaced|Golf: Running", Passes.Ends(outcome));
        Assert.AreEqual("dlss: 1 updated, 1 failed - Golf", outcome.Summary);
        golf.AssertSame(library.Folder("Golf"));
    }

    [TestMethod]
    public async Task A_cancel_between_two_games_starts_no_other_and_says_which_were_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllCancelledException cancelled = await library.CancelledAsync(_alphaGolf, cancel => Passes.AfterTurn("Alpha", cancel.Cancel));

        Assert.AreEqual("Alpha Updated", Passes.Results(cancelled.Done));
        golf.AssertSame(library.Folder("Golf"));
    }

    [TestMethod]
    public async Task A_cancel_during_a_game_rolls_it_back_and_says_which_were_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        TreeSnapshot golf = library.Folder("Golf");

        DlssUpdateAllCancelledException cancelled = await library.CancelledAsync(_alphaGolf, cancel => Passes.AtStep("Golf", 2, cancel.Cancel));

        Assert.AreEqual("Alpha Updated", Passes.Results(cancelled.Done));
        Assert.AreEqual("3.7.20", await library.VersionAsync("Golf/Storage/nvngx_dlss.dll"));
        golf.AssertSame(library.Folder("Golf"), "second-light.json");
    }

    [TestMethod]
    public async Task A_cancel_before_the_pass_starts_says_nothing_was_done()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        DlssUpdateAllCancelledException cancelled = await Assert.ThrowsAsync<DlssUpdateAllCancelledException>(() => library.UpdateAllAsync(_alphaGolf, cancellation: cancel.Token));

        Assert.IsEmpty(cancelled.Done.Games);
    }
}
