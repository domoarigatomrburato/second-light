using Microsoft.Extensions.Logging;
using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>Updates one game for update all, as its update by hand with nothing allowed, under the job lock for that game alone.</summary>
internal delegate Task<DlssUpdateOutcome> GameUpdater(GameEntry game, IProgress<InstallProgress>? progress, CancellationToken cancellationToken);

/// <summary>
/// Which games update all takes (dlss-updates.md, "Update all"), each decided from a fresh read of the game, not a stored row:
/// 64-bit, not marked "keep its own", not running as of one process listing for all of them, no anti-cheat (a folder that
/// cannot be read counting as one), and some file behind NVIDIA's newest. Writes nothing and takes no lock.
/// </summary>
/// <param name="records">Reads the games' records.</param>
/// <param name="processes">The running programs, listed once per choice.</param>
/// <param name="settings">The person's settings: the games marked "keep its own".</param>
/// <param name="logger">Where the runtimes read logs.</param>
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

        IReadOnlyList<GameIdentity> held = settings.DlssHold();
        IReadOnlyList<RunningProcess> snapshot = processes.List();
        List<GameEntry> taken = [];
        foreach (GameEntry game in games)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Eligible(game, held, snapshot, cancellationToken) && await BehindAsync(game, newest, cancellationToken))
            {
                taken.Add(game);
            }
        }

        return taken;
    }

    // Everything but the files: 64-bit, not kept, not running, no anti-cheat, failing closed.
    private static bool Eligible(GameEntry game, IReadOnlyList<GameIdentity> held, IReadOnlyList<RunningProcess> snapshot, CancellationToken cancellationToken)
    {
        string gameFolder = RecordPaths.Folder(game.Folder);
        return game.Bitness == Bitness.Bits64
            && !held.Contains(GameIdentity.Of(game.Folder))
            && RunningGames.Of(snapshot, gameFolder, game.RecordFolder) is null
            && AntiCheatScan.Run(game.RecordFolder, gameFolder, cancellationToken).Verdict == AntiCheatVerdict.None;
    }

    // Some file of the game, read now, behind NVIDIA's newest.
    private async Task<bool> BehindAsync(GameEntry game, RuntimeStamps newest, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await records.FindAsync(game.RecordFolder, cancellationToken);
        GameRuntimeStates states = await RuntimeStateReader.ReadAsync(game.Folder, game.RecordFolder, recorded, logger, cancellationToken);
        return states.Files.Any(file => file.IsBehind(newest));
    }
}

/// <summary>
/// Update all (dlss-updates.md, "Update all"): the games the choice takes, updated one after another, each as its update by hand
/// with nothing allowed, so every guard applies again at its turn. A refused or failed game rolls back whole by its own
/// transaction and the next goes on; a cancellation rolls the game in progress back and starts no other.
/// </summary>
/// <param name="choice">Which games are taken.</param>
/// <param name="update">Updates one game under the job lock.</param>
internal sealed class DlssUpdateAll(UpdateAllChoice choice, GameUpdater update)
{
    /// <summary>Takes the games of <paramref name="games"/> against <paramref name="stamps"/>' newest and updates them in turn.</summary>
    /// <exception cref="DlssUpdateAllCancelledException">The token was cancelled; the games whose turn had ended are listed.</exception>
    public async Task<DlssUpdateAllOutcome> RunAsync(NvidiaStamps stamps, IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        List<DlssUpdateAllGame> done = [];
        try
        {
            await TurnsAsync(stamps, games, progress, done, cancellationToken);
        }
        catch (OperationCanceledException cancelled)
        {
            throw new DlssUpdateAllCancelledException(new(done), cancelled);
        }

        return new(done);
    }

    // Each game taken, in turn, its end added to done.
    private async Task TurnsAsync(NvidiaStamps stamps, IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, List<DlssUpdateAllGame> done, CancellationToken cancellationToken)
    {
        RuntimeStamps? newest = (await stamps.GetAsync(cancellationToken)).Newest;
        foreach (GameEntry game in await choice.TakenAsync(games, newest, cancellationToken))
        {
            done.Add(await TurnAsync(game, progress, cancellationToken));
        }
    }

    // One game's update, told as it starts and, once its lock is released, as it ended.
    private async Task<DlssUpdateAllGame> TurnAsync(GameEntry game, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(new(game, null, null));
        DlssUpdateAllGame ended = Ended(game, await update(game, progress is null ? null : new Steps(game, progress), cancellationToken));
        progress?.Report(new(game, null, ended));
        return ended;
    }

    private static DlssUpdateAllGame Ended(GameEntry game, DlssUpdateOutcome outcome) => new(game, outcome.Refusal switch
    {
        null => DlssUpdateAllResult.Updated,
        { Kind: DlssRefusalKind.Nothing } => DlssUpdateAllResult.Nothing,
        _ => DlssUpdateAllResult.Failed,
    }, outcome);

    // A game's transaction steps, told as update all's.
    private sealed class Steps(GameEntry game, IProgress<DlssUpdateAllProgress> progress) : IProgress<InstallProgress>
    {
        public void Report(InstallProgress value) => progress.Report(new(game, value, null));
    }
}
