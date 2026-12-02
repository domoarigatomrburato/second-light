using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;

namespace SecondLight.Core.Games;

/// <summary>Fills the engine's install request from what the caller chose and what the service knows.</summary>
/// <param name="host">The process's seams.</param>
/// <param name="records">Reads the other installs' records.</param>
/// <param name="store">The per-game state, which lists the folders the tool knows.</param>
internal sealed class InstallRequests(ServiceHost host, IInstallRecords records, GameStateStore store)
{
    /// <summary>
    /// The request for <paramref name="install"/>, whose view has facts and an offer: what the caller chose, with the tool
    /// version, the person's own frame generation files when the tool keeps any, and, for the feeder (the one route that reads
    /// them), the other installs the state store knows with a record.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<RouteInstallRequest> ForAsync(GameInstall install, CancellationToken cancellationToken)
    {
        GameView game = install.Game;
        string ownStore = SettingNames.OwnFrameGenerationStore(host.DataFolder);
        return new()
        {
            Game = game.Entry,
            Offer = game.Offer!,
            Route = install.Route,
            Facts = game.Facts!,
            Settings = install.Settings,
            IgnoreGpuMismatch = install.IgnoreGpuMismatch,
            OffersInstallAnyway = install.OffersInstallAnyway,
            ToolVersion = host.ToolVersion,
            OwnFrameGenerationStore = Directory.Exists(ownStore) ? ownStore : null,
            OtherInstallFolders = install.Route == RouteId.Feeder ? await OtherInstallsAsync(cancellationToken) : [],
        };
    }

    // The install folders the state store lists that hold a readable record; the survey leaves this game's own out.
    private async Task<IReadOnlyList<string>> OtherInstallsAsync(CancellationToken cancellationToken)
    {
        List<string> others = [];
        foreach (string folder in store.Folders().Select(Path.GetFullPath))
        {
            if (await records.FindAsync(folder, cancellationToken) is { Record: not null })
            {
                others.Add(folder);
            }
        }

        return others;
    }
}
