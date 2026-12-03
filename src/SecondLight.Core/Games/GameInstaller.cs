using SecondLight.Core.Install;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Games;

/// <summary>The route install and its preview of what the caller chose, the engine's request filled from what the service knows.</summary>
/// <param name="host">The process's seams.</param>
/// <param name="records">Reads the other installs' records.</param>
/// <param name="installer">The job's route install.</param>
internal sealed class GameInstaller(ServiceHost host, IInstallRecords records, RouteInstaller installer)
{
    /// <summary>The preview of a game with no executable, refused with the library's verdict and read no further; null for a game read whole.</summary>
    public static RoutePreview? UnreadyPreview(GameInstall install) => install.Game.Unready is { } refused ? new(refused, InstallPreview.Of(refused)) : null;

    /// <summary>The install of a game with no executable, refused with the library's verdict before anything; null for a game read whole.</summary>
    public static RouteInstallOutcome? Unready(GameInstall install) => install.Game.Unready is { } refused ? new RouteRefused(refused, AfterGather: false) : null;

    /// <summary>The preview of <paramref name="install"/>, whose view has facts and an offer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<RoutePreview> PreviewAsync(GameInstall install, CancellationToken cancellationToken) =>
        await installer.PreviewAsync(await RequestAsync(install, cancellationToken), cancellationToken);

    /// <summary>The install of <paramref name="install"/>, whose view has facts and an offer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<RouteInstallOutcome> InstallAsync(GameInstall install, IProgress<DownloadProgress>? downloads, IProgress<InstallProgress>? progress, CancellationToken cancellationToken) =>
        await installer.InstallAsync(await RequestAsync(install, cancellationToken), downloads, progress, cancellationToken);

    // The request for install: what the caller chose, with the tool version, the person's own frame generation files when the
    // tool keeps any, and, for the feeder (the one route that reads them), the other installs the state store knows with a record.
    private async Task<RouteInstallRequest> RequestAsync(GameInstall install, CancellationToken cancellationToken)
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
        foreach (string folder in host.GameStates.Folders().Select(Path.GetFullPath))
        {
            if (await records.FindAsync(folder, cancellationToken) is { Record: not null })
            {
                others.Add(folder);
            }
        }

        return others;
    }
}
