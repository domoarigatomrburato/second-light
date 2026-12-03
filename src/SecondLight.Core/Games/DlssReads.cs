using Microsoft.Extensions.Logging;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Games;

/// <summary>A game's DLSS runtimes and its "keep its own" mark over the service's pieces, which <see cref="GameDlss"/> runs on the thread pool.</summary>
/// <param name="parts">The service's process-wide pieces.</param>
internal sealed class DlssReads(JobParts parts)
{
    /// <summary>The DLSS runtimes of <paramref name="game"/> with their states, and whether it is marked "keep its own".</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GameRuntimeStates> RuntimesAsync(GameEntry game, CancellationToken cancellationToken) =>
        RuntimeStateReader.ReadAsync(parts.Records, game, parts.Host.Settings.DlssHold(), parts.Host.Loggers.CreateLogger<GameService>(), cancellationToken);

    /// <summary>Marks <paramref name="game"/> "keep its own", or takes the mark back, in the person's settings.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public void SetKept(GameEntry game, bool kept, CancellationToken cancellationToken) =>
        parts.Host.Settings.SetDlssHold(GameIdentity.Of(game.Folder), kept, cancellationToken);
}
