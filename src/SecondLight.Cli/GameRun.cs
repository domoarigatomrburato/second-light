using SecondLight.Core.Games;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Routes;

namespace SecondLight.Cli;

/// <summary>An install or a check of a game as read: the route chosen or recommended, the settings the options ask for.</summary>
internal static class GameRun
{
    /// <summary>Installs or checks the game <paramref name="view"/> shows as <paramref name="request"/> asks.</summary>
    /// <param name="service">The run's service.</param>
    /// <param name="view">The game as read.</param>
    /// <param name="request">The options.</param>
    /// <param name="dataFolder">The tool's data folder, where the stored frame generation sets are.</param>
    /// <param name="output">Where it prints.</param>
    /// <param name="cancellationToken">Ctrl+C.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> InstallOrCheckAsync(GameService service, GameView view, CliRequest request, string dataFolder, CliOutput output, CancellationToken cancellationToken)
    {
        if (Refused(view, request, output))
        {
            return CliRunner.Failed;
        }

        RouteId? route = request.Route ?? view.Offer?.Recommended;
        RouteSettings settings = Settings(request);
        GameLines.Game(output, view, route, recommended: request.Route is null, settings);
        if (route is not { } chosen)
        {
            return NoRoute(output, view, request);
        }

        if (!Applies(output, view, chosen, settings, dataFolder))
        {
            return CliRunner.Usage;
        }

        GameInstall install = new() { Game = view, Route = chosen, Settings = settings, OffersInstallAnyway = false };
        return request.Action == CliAction.Install
            ? await JobReports.InstallAsync(service, install, output, cancellationToken)
            : await CheckAsync(service, install, output, cancellationToken);
    }

    // The preview, which writes nothing, and the check's lines.
    private static async Task<int> CheckAsync(GameService service, GameInstall install, CliOutput output, CancellationToken cancellationToken)
    {
        InstallPreview preview = (await service.PreviewAsync(install, cancellationToken)).Preview;
        GameLines.Check(output, install.Game, preview, null, install.Route);
        return preview.Blockers.Count == 0 ? CliRunner.Done : CliRunner.Failed;
    }

    /// <summary>The refusal of a job that needs the game's executable, in a folder that holds none.</summary>
    public static void NoExecutable(CliOutput output, GameEntry game) => output.Fail($"no executable found in {game.Folder}");

    // Whether the run stops before printing the game: an install with no executable, or a route the game is not offered.
    private static bool Refused(GameView view, CliRequest request, CliOutput output)
    {
        if (view.Entry.Executable is null && request.Action == CliAction.Install)
        {
            NoExecutable(output, view.Entry);
            return true;
        }

        if (request.Route is { } asked && view.Offer is { } offer && !offer.Allows(asked))
        {
            output.Fail($"route '{asked.Id()}' is not available for this game (options: {Options(offer)})");
            return true;
        }

        return false;
    }

    // No route to take: the game cannot be set up as read, or the offer asks a question first. A check says why; an install
    // names --route and the options when there are any.
    private static int NoRoute(CliOutput output, GameView view, CliRequest request)
    {
        if (request.Action == CliAction.Check)
        {
            GameLines.Check(output, view, null, view.Entry.Unsupported ?? view.Offer?.Reason.Text());
        }
        else if (view.Offer is { Options: [_, ..] } offer)
        {
            output.Fail($"no route is recommended for this game - choose one with --route (options: {Options(offer)})");
        }
        else
        {
            output.Fail(view.Entry.Unsupported ?? view.Offer?.Reason.Text() ?? "");
        }

        return CliRunner.Failed;
    }

    // The routes the game is offered, as --route takes them.
    private static string Options(RouteChoice offer) => string.Join(" ", offer.Options.Select(option => option.Route.Id()));

    // The settings the options ask for, as given: the install reads only those the route shows.
    private static RouteSettings Settings(CliRequest request) => RouteSettings.Default with
    {
        Dxvk = request.Dxvk,
        SwapRemixRuntime = request.RemixSwap,
        VrHeadset = request.Vr,
        UseNvidiaCard = !request.NoGpuPreference,
        OptiScalerBuild = request.OptiBuild,
        HelperProcess = request.FeedHelper,
        OwnFrameGeneration = request.OwnFrameGeneration,
    };

    // Says which of the options naming a build or files the route does not show, so ignores; false when --own-fg, shown,
    // names a set the tool keeps no copy of.
    private static bool Applies(CliOutput output, GameView view, RouteId route, RouteSettings settings, string dataFolder)
    {
        if (view.Facts is not { } facts)
        {
            return true;
        }

        if (settings.OptiScalerBuild is not null && !ShownSettings.For(route, facts, settings).Contains(RouteSetting.OptiScalerBuild))
        {
            output.Error.WriteLine("note: --opti-build applies to --route optiscaler only; ignored here");
        }

        if (settings.OwnFrameGeneration is not { } own)
        {
            return true;
        }

        if (ShownSettings.WhyHidden(route, facts, settings, RouteSetting.OwnFrameGeneration) is { } hidden)
        {
            output.Error.WriteLine(hidden == SettingHiddenBy.GraphicsApi
                ? $"note    : --own-fg applies to D3D12 games only ({ApiNames.Of(facts.Api)} here); ignored"
                : "note    : --own-fg applies to --route optiscaler only; ignored here");
            return true;
        }

        if (own.IsStoredIn(SettingNames.OwnFrameGenerationStore(dataFolder)))
        {
            return true;
        }

        output.Fail($"--own-fg: no copy of {own.StoreFolder()} is stored yet - give the path of the .dll you downloaded");
        return false;
    }
}
