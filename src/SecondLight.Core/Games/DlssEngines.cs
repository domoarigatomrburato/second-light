using SecondLight.Core.Components;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>
/// Builds the DLSS jobs' engines, each ready, over the process-wide pieces and the person's settings: NVIDIA's newest, the
/// update, restore original, update all's choice and its pass; and reads a game's runtimes and its "keep its own" mark. Each job
/// logs as itself.
/// </summary>
/// <param name="pieces">The process-wide pieces.</param>
internal sealed class DlssEngines(JobPieces pieces)
{
    /// <summary>
    /// The DLSS runtimes of <paramref name="game"/> with their states, and whether it is marked "keep its own"; reads, as the
    /// page's read of a game does, logging as the service.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameRuntimeStates> RuntimesAsync(GameEntry game, CancellationToken cancellationToken)
    {
        bool kept = KeptGames.IsKept(pieces.Host.Settings.DlssHold(), game);
        return await RuntimeStateReader.ReadAsync(pieces.Records, game, pieces.Logger<GameService>(), cancellationToken) with { Kept = kept };
    }

    /// <summary>Marks <paramref name="game"/> "keep its own" (<paramref name="kept"/>), or takes the mark back, in the person's settings.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for another writer of the settings.</exception>
    public void SetKept(GameEntry game, bool kept, CancellationToken cancellationToken) =>
        pieces.Host.Settings.SetDlssHold(KeptGames.Key(game), kept, cancellationToken);

    /// <summary>NVIDIA's newest runtimes, in a new run under the job's token.</summary>
    public NvidiaStamps Newest(CancellationToken cancellationToken) => pieces.Sources.Stamps(pieces.Sources.Run(cancellationToken), cancellationToken);

    /// <summary>The DLSS update, in a new run of NVIDIA's stamps and list under the job's token: one game's, or update all's pass.</summary>
    public DlssUpdate Update(CancellationToken cancellationToken)
    {
        ComponentRun run = pieces.Sources.Run(cancellationToken);
        return new(Parts<DlssUpdate>(), pieces.Sources.Stamps(run, cancellationToken), run.Nvidia, pieces.Sources.Files());
    }

    /// <summary>Restore original.</summary>
    public DlssRestore Restore() => new(Parts<DlssRestore>());

    /// <summary>Which games update all takes.</summary>
    public UpdateAllChoice Choice() =>
        new(pieces.Records, pieces.Host.Processes, pieces.Host.Settings, pieces.Logger<UpdateAllChoice>());

    /// <summary>Update all in one run of NVIDIA's stamps and list under the job's token, each game's turn under <paramref name="take"/>.</summary>
    public DlssUpdateAll UpdateAll(TurnLock take, CancellationToken cancellationToken) =>
        new(Choice(), take, Update(cancellationToken), pieces.Logger<DlssUpdateAll>());

    // The DLSS job's pieces, logging as TJob.
    private DlssJobParts Parts<TJob>() => new(pieces.PartsFor<TJob>(), pieces.Refusals(), pieces.Host.ToolVersion, pieces.Host.Settings);
}
