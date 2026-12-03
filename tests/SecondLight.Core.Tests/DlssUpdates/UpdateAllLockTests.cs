using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
using SecondLight.Core.Library;
using SecondLight.Core.Tests.Games;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// Update all and the job lock (dlss-updates.md, "Update all"; platform.md, "Jobs"): each game's turn takes the lock alone, so a
/// job that comes between two games runs between them, and each side of a wait is told what the other is doing.
/// </summary>
[TestClass]
public sealed class UpdateAllLockTests(TestContext testContext)
{
    private static readonly string[] _alphaGolf = ["Alpha", "Golf"];
    private static readonly string[] _alpha = ["Alpha"];
    private static readonly string[] _alphaBravo = ["Alpha", "Bravo"];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_job_that_takes_the_lock_between_two_games_runs_and_the_pass_waits_saying_so()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaGolf);
        OtherJob other = new(library.Bed.Service, Ct);

        DlssUpdateAllOutcome outcome = await library.UpdateAllAsync(_alphaGolf, Passes.AfterTurn("Alpha", other.Take), other);

        Assert.AreEqual("Alpha Updated|Golf Updated", Passes.Results(outcome));
        Assert.AreEqual("install on Other", string.Join("|", other.Waited));
    }

    [TestMethod]
    public async Task A_job_waiting_for_update_all_is_told_update_all_on_the_game()
    {
        using LibraryBed library = await LibraryBed.NewAsync(testContext, _alphaBravo);
        WaitingRestore restore = new(library.Bed.Service, await library.GameAsync("Bravo"), Ct);

        _ = await library.UpdateAllAsync(_alpha, Passes.AtStep("Alpha", 1, restore.Start));

        Assert.AreEqual("update all on Alpha", await restore.HolderAsync());
    }

    /// <summary>Another job, which takes the lock when told and lets it go once update all says it waits for it.</summary>
    private sealed class OtherJob(ServiceBed bed, CancellationToken cancellationToken) : IProgress<JobWaiting>
    {
        private IAsyncDisposable? _held;

        /// <summary>What the pass was told it waits for.</summary>
        public List<string?> Waited { get; } = [];

        public void Take() => _held = bed.HoldAsync("install on Other", cancellationToken).GetAwaiter().GetResult();

        public void Report(JobWaiting value)
        {
            Waited.Add(value.Holder);
            _held?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    /// <summary>A restore original of <paramref name="game"/>, started while update all holds the lock, which waits for it.</summary>
    private sealed class WaitingRestore(ServiceBed bed, GameEntry game, CancellationToken cancellationToken)
    {
        private readonly WaitRecorder _waiting = new();
        private Task<DlssRestoreOutcome>? _restore;

        // Returns once the restore says it waits, so the pass keeps the lock until then.
        public void Start()
        {
            _restore = bed.Service(_waiting).Dlss.RestoreAsync(game, [], cancellationToken);
            _ = _waiting.Told.Wait(TimeSpan.FromSeconds(3), cancellationToken);
        }

        /// <summary>What the restore was told it waited for, once it ran.</summary>
        public async Task<string?> HolderAsync()
        {
            _ = await _restore!;
            return (await _waiting.Told).Holder;
        }
    }
}
