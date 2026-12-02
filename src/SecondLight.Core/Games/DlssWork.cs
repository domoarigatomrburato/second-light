using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Games;

/// <summary>The DLSS update's reads and jobs over the service's pieces, which <see cref="GameDlss"/> runs on the thread pool and under the job lock.</summary>
/// <param name="parts">The service's process-wide pieces.</param>
internal sealed class DlssWork(JobParts parts)
{
    /// <summary>NVIDIA's stamps and list in a new run under <paramref name="cancellationToken"/>.</summary>
    public (NvidiaStamps Stamps, NvidiaRuntimes Runtimes) Nvidia(CancellationToken cancellationToken) => parts.Sources.Nvidia(cancellationToken);

    /// <summary>The game's runtimes with their states, and whether it is kept.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameRuntimeStates> ReadAsync(GameEntry game, CancellationToken cancellationToken) =>
        await RuntimeStateReader.ReadAsync(game.Folder, game.RecordFolder, await parts.Records.FindAsync(game.RecordFolder, cancellationToken), Logger, cancellationToken) with
        {
            Kept = IsKept(game),
        };

    /// <summary>The update of <paramref name="request"/>'s game, in a new run of NVIDIA's stamps and list.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public Task<DlssUpdateOutcome> UpdateAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, NvidiaRuntimes runtimes) = Nvidia(cancellationToken);
        return Update(stamps, runtimes).RunAsync(request, progress, cancellationToken);
    }

    /// <summary>Restore original of <paramref name="families"/>, each named.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public Task<DlssRestoreOutcome> RestoreAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken) =>
        new DlssRestore(parts.Folders.Dlss()).RunAsync(game, families, cancellationToken);

    /// <summary>Whether the game is marked "keep its own".</summary>
    public bool IsKept(GameEntry game) => parts.Settings.IsHeld(GameIdentity.Of(game.Folder));

    /// <summary>Marks the game "keep its own", or takes the mark back.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public void SetKept(GameEntry game, bool kept, CancellationToken cancellationToken) => parts.Settings.SetDlssHold(GameIdentity.Of(game.Folder), kept, cancellationToken);

    /// <summary>The update of one game over <paramref name="stamps"/> and <paramref name="runtimes"/>, a run's.</summary>
    public DlssUpdate Update(NvidiaStamps stamps, NvidiaRuntimes runtimes) => new(parts.Folders.Dlss(), stamps, runtimes, parts.Sources.Files(), parts.Settings);

    /// <summary>Where the reads log.</summary>
    public ILogger Logger => parts.Host.Loggers.CreateLogger<GameService>();
}

/// <summary>Update all over the service's pieces: which games it takes, and the pass, each game's turn under the job lock.</summary>
/// <param name="parts">The service's process-wide pieces.</param>
/// <param name="work">Builds each game's update.</param>
/// <param name="take">Takes the service's job lock for each game's turn.</param>
internal sealed class UpdateAllWork(JobParts parts, DlssWork work, JobLockTaker take)
{
    /// <summary>Which games update all takes.</summary>
    public UpdateAllChoice Choice() => new(parts.Records, parts.Host.Processes, parts.Settings, work.Logger);

    /// <summary>Update all in one run of NVIDIA's stamps and list.</summary>
    /// <exception cref="DlssUpdateAllCancelledException">The token was cancelled.</exception>
    public Task<DlssUpdateAllOutcome> RunAsync(IReadOnlyList<GameEntry> games, IProgress<DlssUpdateAllProgress>? progress, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, NvidiaRuntimes runtimes) = work.Nvidia(cancellationToken);
        DlssUpdate update = work.Update(stamps, runtimes);
        return new DlssUpdateAll(Choice(), (game, steps, token) => TurnAsync(update, game, steps, token)).RunAsync(stamps, games, progress, cancellationToken);
    }

    // One game's update with nothing allowed, under the job lock for that turn alone.
    private async Task<DlssUpdateOutcome> TurnAsync(DlssUpdate update, GameEntry game, IProgress<InstallProgress>? steps, CancellationToken cancellationToken)
    {
        using IDisposable held = await take(GameService.Jobs.DlssUpdateAll, game, cancellationToken);
        return await update.RunAsync(new(game, RuntimeFamilies.All, AllowAntiCheat: false, AllowKept: false), steps, cancellationToken);
    }
}
