using Microsoft.Extensions.Logging;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Library;

namespace SecondLight.Core.Games;

/// <summary>Update all over the service's pieces: which games it takes, and the pass, each game's turn under the job lock.</summary>
/// <param name="parts">The service's process-wide pieces.</param>
/// <param name="take">Takes the service's job lock for each game's turn.</param>
internal sealed class UpdateAllWork(JobParts parts, JobLockTaker take)
{
    /// <summary>Which games update all takes.</summary>
    public UpdateAllChoice Choice() => new(parts.Folders.Dlss<UpdateAllChoice>());

    /// <summary>Update all in one run of NVIDIA's stamps and list, the newest asked once.</summary>
    /// <exception cref="DlssUpdateAllCancelledException">The token was cancelled.</exception>
    /// <exception cref="DlssUpdateAllStoppedException">The job lock was refused between two games.</exception>
    public Task<DlssUpdateAllOutcome> RunAsync(IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, DlssUpdate update) = parts.Sources.DlssUpdate(parts.Folders.Dlss<DlssUpdate>(), cancellationToken);
        return Pass(update).RunAsync(stamps, games, progress, cancellationToken);
    }

    // The pass over update, each game updated with nothing allowed under the job lock for its turn alone.
    private DlssUpdateAll Pass(DlssUpdate update) =>
        new(Choice(), TakeTurnAsync, Updating(update), parts.Host.Space, parts.Host.Loggers.CreateLogger<DlssUpdateAll>());

    private Task<IDisposable> TakeTurnAsync(GameEntry game, CancellationToken cancellationToken) => take(GameService.Jobs.DlssUpdateAll, game, cancellationToken);

    private static GameUpdater Updating(DlssUpdate update) => (game, steps, token) => update.RunAsync(new(game, RuntimeFamilies.All), steps, token);
}
