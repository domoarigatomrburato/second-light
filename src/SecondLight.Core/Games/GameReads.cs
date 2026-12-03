using Microsoft.Extensions.Logging;
using SecondLight.Core.Gpu;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Games;

/// <summary>The service's reading of a game: writes nothing, takes no lock, asks nothing of the network.</summary>
/// <param name="pieces">The process-wide pieces: the process's seams and the folders' records.</param>
internal sealed class GameReads(JobPieces pieces)
{
    // A failed read is tried again by the next view rather than kept for the service's life.
    private readonly Lazy<GpuFacts> _gpu = new(() => GpuFacts.From(pieces.Host.Gpu.Read()), LazyThreadSafetyMode.PublicationOnly);
    private readonly ILogger _logger = pieces.Host.Loggers.CreateLogger<GameService>();

    /// <summary>The game in <paramref name="folder"/>, read as one the person added by hand (<see cref="FolderEntryAsync"/>), then its view.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameView> FolderAsync(string folder, CancellationToken cancellationToken) =>
        await EntryAsync(await FolderEntryAsync(folder, cancellationToken), cancellationToken);

    /// <summary>
    /// The entry of the game in <paramref name="folder"/>, read as one the person added by hand. With no executable left, its
    /// install folder is the one the tool installed to below it, so an uninstall still finds the record there.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameEntry> FolderEntryAsync(string folder, CancellationToken cancellationToken)
    {
        GameEntry game = await ManualGames.ReadEntryAsync(Path.GetFullPath(folder), new(pieces.Host.Choices, pieces.Records, pieces.Host.ApiSearch), cancellationToken);
        return game.Executable is null && await InstalledFolders.FirstBelowAsync(pieces.Host.GameStates, pieces.Records, game.FullFolder, cancellationToken) is { } installFolder
            ? game with { InstallFolder = installFolder }
            : game;
    }

    /// <summary>The view of <paramref name="game"/>: its record read now, and with an executable, what it ships read with that record, the facts and the offer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameView> EntryAsync(GameEntry game, CancellationToken cancellationToken)
    {
        string installFolder = game.RecordFolder;
        RecordedInstall? recorded = await pieces.Records.FindAsync(installFolder, cancellationToken);
        GameView view = new()
        {
            Entry = game,
            Gpu = _gpu.Value,
            Record = recorded,
            Runtimes = null,
            Facts = null,
            Offer = null,
            InstallFolder = installFolder,
        };
        return game.Executable is { } executable ? await WithRoutesAsync(view, Path.GetFullPath(executable), cancellationToken) : view;
    }

    // view with what the game ships, read with its record, the facts and the offer.
    private async Task<GameView> WithRoutesAsync(GameView view, string executable, CancellationToken cancellationToken)
    {
        GameEntry game = view.Entry;
        string gameFolder = game.FullFolder;
        GameRuntimes runtimes = await GameRuntimesReader.ReadAsync(executable, gameFolder, view.InstallFolder, view.Record, cancellationToken);
        RouteFolderFacts folder = await RouteFolderReader.ReadAsync(gameFolder, view.InstallFolder, executable, view.Record, cancellationToken);
        return view with
        {
            Runtimes = runtimes,
            Facts = RouteFacts.Of(game, runtimes, view.Gpu, folder),
            Offer = Offer(game, runtimes, view.Gpu),
        };
    }

    // The routes offered to game, shipping runtimes, on gpu; no shared results.
    private RouteChoice Offer(GameEntry game, GameRuntimes runtimes, GpuFacts gpu) =>
        RouteDecision.Decide(new(game.Api, game.Bitness, runtimes, gpu) { Detected = game.Detected }, _logger);
}
