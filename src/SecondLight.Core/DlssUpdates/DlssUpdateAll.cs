using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>Takes the job lock for <paramref name="game"/>'s turn alone; disposing the answer releases it.</summary>
internal delegate Task<IDisposable> TurnLock(GameEntry game, CancellationToken cancellationToken);

/// <summary>
/// Which games update all takes (dlss-updates.md, "Update all"), each decided from a fresh read of the game, not a stored row: the
/// guards an update by hand applies (<see cref="UpdateEligibility"/>) with nothing allowed, against one process listing and one
/// read of the kept games for all of them, and some file behind NVIDIA's newest: the free guards first, then the walk for a file
/// behind, so only the games behind are scanned for an anti-cheat. Takes no lock and writes nothing into the games' folders; reading the settings, as any read of them does, may set
/// a damaged settings file aside.
/// </summary>
/// <param name="records">The games' records.</param>
/// <param name="processes">The running programs.</param>
/// <param name="settings">The person's settings, with the kept games.</param>
/// <param name="logger">Where a damaged record read is logged.</param>
internal sealed class UpdateAllChoice(InstallRecords records, IProcesses processes, SettingsStore settings, ILogger logger)
{
    /// <summary>The games of <paramref name="games"/> update all takes against <paramref name="newest"/>, in their order; none without a newest.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<IReadOnlyList<GameEntry>> TakenAsync(IReadOnlyList<GameEntry> games, RuntimeStamps? newest, CancellationToken cancellationToken)
    {
        if (newest is null)
        {
            return [];
        }

        IReadOnlySet<GameIdentity> held = settings.DlssHold();
        var listed = ListedProcesses.Of(processes);
        List<GameEntry> taken = [];
        foreach (GameEntry game in games)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await TakesAsync(game, newest, listed, held, cancellationToken))
            {
                taken.Add(game);
            }
        }

        return taken;
    }

    // Whether game passes an update by hand's guards with nothing allowed and some file of it is behind newest: the guards that
    // cost nothing first (64-bit, not kept, not running as of the listing), then the walk, then the anti-cheat scan.
    private async Task<bool> TakesAsync(GameEntry game, RuntimeStamps newest, IProcesses listed, IReadOnlySet<GameIdentity> held, CancellationToken cancellationToken) =>
        UpdateEligibility.Architecture(game) is null
        && UpdateEligibility.Kept(game, held) is null
        && DlssRefusals.Running(game, listed, JobWording.Update) is null
        && await BehindAsync(game, newest, cancellationToken)
        && UpdateEligibility.AntiCheat(game, cancellationToken) is null;

    private async Task<bool> BehindAsync(GameEntry game, RuntimeStamps newest, CancellationToken cancellationToken) =>
        (await RuntimeStateReader.ReadAsync(records, game, logger, cancellationToken)).Files.Any(file => file.IsBehind(newest));
}

/// <summary>
/// Update all (dlss-updates.md, "Update all"): the games the choice takes, updated one after another, each as its update by hand
/// with nothing allowed, under the job lock for its turn alone, so every guard applies again at its turn. A refused game, or one
/// whose update fails, ends failed (its transaction rolls back whole) and the next goes on; a cancellation rolls the game in
/// progress back and starts no other, and so does a job lock that cannot be taken.
/// </summary>
/// <param name="choice">Which games are taken.</param>
/// <param name="take">Takes the job lock for each turn.</param>
/// <param name="update">The update each game runs as by hand, with nothing allowed: NVIDIA's newest asked once, its files hashed once.</param>
/// <param name="logger">Where a game's failure is logged.</param>
internal sealed partial class DlssUpdateAll(UpdateAllChoice choice, TurnLock take, DlssUpdate update, ILogger logger)
{
    /// <summary>
    /// Takes the games of <paramref name="games"/> against the update's newest and updates them in turn; its stamps remember their
    /// answer, so each turn decides against the newest the choice used.
    /// </summary>
    /// <exception cref="DlssUpdateAllCancelledException">The token was cancelled; the games whose turn had ended are listed.</exception>
    /// <exception cref="DlssUpdateAllStoppedException">The pass could not go on (the job lock refused); the games whose turn had ended are listed.</exception>
    public async Task<DlssUpdateAllOutcome> RunAsync(IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        List<DlssUpdateAllGame> done = [];
        try
        {
            RuntimeStamps? newest = await update.NewestAsync(cancellationToken);
            foreach (GameEntry game in await choice.TakenAsync(games, newest, cancellationToken))
            {
                done.Add(await TurnAsync(game, progress, cancellationToken));
            }
        }
        catch (OperationCanceledException cancelled)
        {
            throw new DlssUpdateAllCancelledException(new(done), cancelled);
        }
        catch (Exception stopped)
        {
            throw new DlssUpdateAllStoppedException(new(done), stopped);
        }

        return new(done);
    }

    // One game's update under the job lock, told as it starts and, once the lock is released, as it ended.
    private async Task<DlssUpdateAllGame> TurnAsync(GameEntry game, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(new DlssTurnStarted(game));
        DlssUpdateAllGame ended;
        using (await take(game, cancellationToken))
        {
            ended = new(game, await OutcomeAsync(game, progress, cancellationToken));
        }

        progress?.Report(new DlssTurnEnded(ended));
        return ended;
    }

    // The game's update; one that fails other than by a cancellation is that game's failure, in its cause's words.
    private async Task<DlssUpdateOutcome> OutcomeAsync(GameEntry game, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        try
        {
            return await update.RunAsync(new(game, RuntimeFamilies.All), progress is null ? null : new Steps(game, progress), cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            LogFailed(logger, failure, game.Folder);
            return new() { Refusal = update.Failed(failure, game) };
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Update all could not update the game in {Folder}")]
    private static partial void LogFailed(ILogger logger, Exception failure, string folder);

    // A game's transaction steps, told as update all's.
    private sealed class Steps(GameEntry game, IProgress<DlssUpdateAllProgress> progress) : IProgress<InstallProgress>
    {
        public void Report(InstallProgress value) => progress.Report(new DlssTurnStep(game, value));
    }
}
