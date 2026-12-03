using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>Takes the service's job lock for <paramref name="job"/> on <paramref name="game"/>; disposing the answer releases it.</summary>
internal delegate Task<IDisposable> JobLockTaker(string job, GameEntry game, CancellationToken cancellationToken);

/// <summary>
/// The games service's DLSS update (dlss-updates.md): reading a game's runtimes writes nothing into its folder, takes no lock and
/// asks nothing of the network; NVIDIA's newest is asked apart; the update and restore original each hold the job lock for their whole run, and
/// update all for each game's turn. "Keep its own" lives in the person's settings, whose own lock guards it: setting it is no job.
/// </summary>
public sealed class GameDlss
{
    private readonly JobParts _parts;
    private readonly DlssReads _reads;
    private readonly UpdateAllWork _all;
    private readonly JobLockTaker _take;

    /// <param name="parts">The service's process-wide pieces the reads and jobs are built over.</param>
    /// <param name="take">Takes the service's job lock for a job on a game.</param>
    internal GameDlss(JobParts parts, JobLockTaker take)
    {
        _parts = parts;
        _reads = new(parts);
        _all = new(parts, take);
        _take = take;
    }

    /// <summary>
    /// The DLSS runtimes of <paramref name="game"/>, each with its state, read from the record and the disk, and whether the game
    /// is marked "keep its own". Writes nothing into the folder, hashes nothing, takes no lock and asks nothing of the network
    /// (reading the settings, as any read of them does, may set a damaged settings file aside): whether a file is behind is
    /// <see cref="GameRuntime.IsBehind"/> against <see cref="NewestRuntimesAsync"/>'s answer, asked apart.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameRuntimeStates> ReadRuntimesAsync(GameEntry game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Task.Run(() => _reads.RuntimesAsync(game, cancellationToken), cancellationToken);
    }

    /// <summary>NVIDIA's newest DLSS runtimes, by the versions stamped in its files at its newest tag. Asks the network; takes no lock.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<NewestRuntimes> NewestRuntimesAsync(CancellationToken cancellationToken) =>
        Task.Run(() => _parts.Sources.Nvidia(cancellationToken).Stamps.GetAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Updates <paramref name="request"/>'s game's DLSS runtimes to NVIDIA's newest as one job, under the job lock: one transaction
    /// of the DLSS update layer that commits whole or rolls back whole.
    /// </summary>
    /// <param name="request">The game, the families asked and whether an anti-cheat and a game marked "keep its own" are allowed.</param>
    /// <param name="progress">Where the transaction reports its steps.</param>
    /// <param name="cancellationToken">Stops the wait for the lock, or the update: during the transaction, rolled back.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<DlssUpdateOutcome> UpdateAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Game, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Families, nameof(request));
        DlssUpdateRequest named = request with { Families = Named(request.Families) };
        return LockedAsync(GameService.Jobs.DlssUpdate, request.Game, () => _parts.Sources.DlssUpdate(_parts.Folders.Dlss<DlssUpdate>(), cancellationToken).Update.RunAsync(named, progress, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Puts back, under the job lock, the game's own runtimes of <paramref name="families"/> (every family when empty) that the
    /// DLSS update replaced: one transaction that commits whole or rolls back whole.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public Task<DlssRestoreOutcome> RestoreAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(families);
        IReadOnlyCollection<RuntimeFamily> named = Named(families);
        return LockedAsync(GameService.Jobs.DlssRestore, game, () => new DlssRestore(_parts.Folders.Dlss<DlssRestore>()).RunAsync(game, named, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Marks <paramref name="game"/> "keep its own" (<paramref name="kept"/>) or takes the mark back ("allow updates"), in the
    /// person's settings. Takes no job lock: it writes no game folder, the settings' own lock keeps it from losing another write,
    /// and a job reads the mark again at its guard. Kept in memory, with a notice from the settings, when it cannot be written.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for another writer of the settings.</exception>
    public Task SetKeptAsync(GameEntry game, bool kept, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Task.Run(() => _reads.SetKept(game, kept, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// The games of <paramref name="games"/> update all would take now against <paramref name="newest"/>: the page's "update all
    /// (N)". Each is read fresh: some file behind, then 64-bit, not running as of one process listing for all of them, no
    /// anti-cheat (a folder that cannot be read counts as one) and not marked "keep its own". None without a newest. Writes
    /// nothing into the games' folders, takes no lock and asks nothing of the network; reading the settings, as any read of them
    /// does, may set a damaged settings file aside.
    /// </summary>
    /// <param name="games">The library's games, hidden ones already left out.</param>
    /// <param name="newest">NVIDIA's newest, as <see cref="NewestRuntimesAsync"/> answered.</param>
    /// <param name="cancellationToken">Stops the reads.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<IReadOnlyList<GameEntry>> UpdateAllTakesAsync(IReadOnlyList<GameEntry> games, RuntimeStamps? newest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        return Task.Run(() => _all.Choice().TakenAsync(games, newest, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Update all: asks NVIDIA's newest once, takes the games of <paramref name="games"/> as <see cref="UpdateAllTakesAsync"/>
    /// does, then updates them one after another, each as its update by hand with nothing allowed, under the job lock for its
    /// turn alone, so a job waiting between two games runs between them. A refused or failed game rolls back whole and the next
    /// goes on, a failure outside its transaction told in install's words.
    /// </summary>
    /// <param name="games">The library's games, hidden ones already left out.</param>
    /// <param name="progress">Told each game's turn as it starts, its transaction's steps, and how it ended.</param>
    /// <param name="cancellationToken">Stops the pass: the game in progress rolls back, and no other starts.</param>
    /// <exception cref="DlssUpdateAllCancelledException">The token was cancelled; the games whose turn had ended are listed.</exception>
    /// <exception cref="DlssUpdateAllStoppedException">
    /// The pass stopped before its next game, its cause inside: a <see cref="JobLockRefusedException"/> when another copy of the tool
    /// running as administrator holds the job lock. The games whose turn had ended are listed.
    /// </exception>
    public Task<DlssUpdateAllOutcome> UpdateAllAsync(IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        // Not cancelled before it starts: a cancellation always comes as the pass's own, listing what was done.
        return Task.Run(() => _all.RunAsync(games, progress, cancellationToken), CancellationToken.None);
    }

    // Every family when none is named.
    private static IReadOnlyCollection<RuntimeFamily> Named(IReadOnlyCollection<RuntimeFamily> families) => families.Count == 0 ? RuntimeFamilies.All : families;

    // run on the thread pool, under the job lock for job on game.
    private Task<T> LockedAsync<T>(string job, GameEntry game, Func<Task<T>> run, CancellationToken cancellationToken) =>
        Task.Run(
            async () =>
            {
                using IDisposable held = await _take(job, game, cancellationToken);
                return await run();
            },
            cancellationToken);
}
