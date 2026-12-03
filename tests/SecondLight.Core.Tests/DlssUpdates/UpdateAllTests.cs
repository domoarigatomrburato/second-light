using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// Update all (dlss-updates.md, "Update all") over a library of the spec's fixture games: which games it takes, from a fresh read
/// of each, and the count the page shows, which agrees with it and writes nothing.
/// </summary>
[TestClass]
public sealed class UpdateAllTests(TestContext testContext)
{
    private static readonly string[] _taken = ["Alpha", "Golf", "Lima"];
    private static readonly string[] _neverTaken = ["Bravo", "Charlie", "Delta", "Echo", "Hotel", "Kilo"];
    private static readonly string[] _alphaGolf = ["Alpha", "Golf"];

    [TestMethod]
    public async Task Update_all_takes_exactly_the_games_behind_that_may_be_taken_and_leaves_the_others_as_they_were()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        IReadOnlyDictionary<string, TreeSnapshot> before = library.Folders();

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync([]);

        Assert.AreEqual("Alpha Updated|Golf Updated|Lima Failed", Passes.Results(outcome));
        Assert.AreEqual("dlss: 2 updated, 1 failed - Lima", outcome.Summary);
        library.AssertUnchanged(before, "Alpha", "Golf");
    }

    [TestMethod]
    public async Task Each_game_taken_says_what_it_replaced_or_why_it_rolled_back()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _taken);
        PassPoint told = Passes.Listening();

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_taken, told);

        Assert.AreEqual("Alpha: 2 replaced|Golf: 2 replaced|Lima: rolled back", Passes.Ends(outcome));
        Assert.AreEqual(NewDlss, await library.VersionAsync("Golf/Storage/nvngx_dlss.dll"));
        Assert.AreEqual("Alpha|Alpha step|Alpha Updated", told.Told("Alpha"));
    }

    [TestMethod]
    public async Task The_count_takes_what_the_pass_takes_and_writes_nothing_and_takes_no_lock()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);

        (string taken, string? written) = await library.CountWhileLockedAsync();

        Assert.AreEqual("Alpha|Golf|Lima", taken);
        Assert.IsNull(written);
        Assert.AreEqual(taken, Passes.Taken(await library.UpdateAllAsync([])));
    }

    [TestMethod]
    public async Task The_count_lists_the_processes_once_for_every_game()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);
        int listings = library.Listings;

        _ = await library.TakesAsync();

        Assert.AreEqual(listings + 1, library.Listings);
    }

    [TestMethod]
    public async Task A_pass_that_takes_no_game_lists_the_processes_once()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _neverTaken);
        int listings = library.Listings;

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_neverTaken);

        Assert.IsEmpty(outcome.Games);
        Assert.AreEqual("dlss: 0 updated", outcome.Summary);
        Assert.AreEqual(listings + 1, library.Listings);
    }

    [TestMethod]
    public async Task With_no_newest_from_NVIDIA_no_game_is_counted()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext);

        Assert.AreEqual("", await library.TakesAsync(await library.GamesAsync(), null));
    }

    [TestMethod]
    public async Task A_game_that_became_current_after_the_count_is_not_counted()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        string counted = await library.TakesAsync(_alphaGolf);
        DlssUpdateOutcome alone = await library.UpdateOneAsync("Alpha");

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf);

        Assert.AreEqual("Alpha|Golf", counted);
        Assert.IsNull(alone.Refusal, alone.Refusal?.Text);
        Assert.AreEqual("Golf Updated", Passes.Results(outcome));
        Assert.AreEqual("dlss: 1 updated", outcome.Summary);
    }

    [TestMethod]
    public async Task Each_turn_checks_NVIDIAs_files_again()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf);

        List<string> checkedFiles = library.Bed.Signatures.Checked;
        Assert.AreEqual("Alpha: 2 replaced|Golf: 2 replaced", Passes.Ends(outcome));
        Assert.AreEqual(2, checkedFiles.Count(path => path.EndsWith($"-{Dlss}", StringComparison.Ordinal)), string.Join("|", checkedFiles));
    }
}
