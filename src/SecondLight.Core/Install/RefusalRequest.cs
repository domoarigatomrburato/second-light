using SecondLight.Core.Executables;
using SecondLight.Core.Library;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>What the first phase of an install checks: the game as read, the routes it is offered, the settings, the card and the plan.</summary>
internal sealed record RefusalRequest
{
    /// <param name="game">The game, as the library read it.</param>
    /// <param name="offer">The game's route dropdown, which the plan's route must be on and usable.</param>
    /// <param name="facts">The game and the card as the routes read them.</param>
    /// <param name="settings">The person's settings; only those the route shows for the game are read.</param>
    /// <param name="plan">The install the route wants, which the transaction would run.</param>
    /// <param name="survey">The folder as the route plans surveyed it; null for a plan built by hand.</param>
    public RefusalRequest(GameEntry game, RouteChoice offer, RouteFacts facts, RouteSettings settings, InstallPlan plan, Plans.FolderSurvey? survey)
    {
        Game = game;
        Offer = offer;
        Facts = facts;
        Settings = settings;
        Plan = plan;
        Survey = survey;
    }

    /// <summary>The game, as the library read it.</summary>
    public GameEntry Game { get; init; }

    /// <summary>The game's route dropdown: a route that is not on it, or not usable, cannot be chosen (routes.md, "What the person can override").</summary>
    public RouteChoice Offer { get; init; }

    /// <summary>The route the plan installs.</summary>
    public RouteId Route => Plan.Header.Route;

    /// <summary>The route's entry of the game's dropdown: its reliability and its driver warnings; null when the game is not offered it.</summary>
    public RouteOption? Option => Offer.OptionOf(Route);

    /// <summary>The game and the card as the routes read them.</summary>
    public RouteFacts Facts { get; init; }

    /// <summary>The person's settings; only those the route shows for the game are read.</summary>
    public RouteSettings Settings { get; init; }

    /// <summary>The install the route wants, which the transaction would run; its folders are read full from <see cref="InstallFolder"/> and <see cref="GameFolder"/>.</summary>
    public InstallPlan Plan
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
            InstallFolder = Path.GetFullPath(value.InstallFolder);
            GameFolder = Path.GetFullPath(value.GameFolder);
        }
    }

    /// <summary>The plan's install folder, full.</summary>
    public string InstallFolder { get; private init; } = "";

    /// <summary>The plan's game folder, full.</summary>
    public string GameFolder { get; private init; } = "";

    /// <summary>"Install anyway" on a card DLSS cannot run on: a one-off, never kept.</summary>
    public bool IgnoreGpuMismatch { get; init; }

    /// <summary>The tool's own copy of the person's frame generation files (<c>own-fg</c> in its data folder); null when it has none.</summary>
    public string? OwnFrameGenerationStore { get; init; }

    /// <summary>The folder as the route plans surveyed it, which says what sits under the name ReShade loads as; null when not surveyed.</summary>
    public Plans.FolderSurvey? Survey { get; init; }

    /// <summary>The Agility SDK request this Windows cannot meet, when the executable makes one.</summary>
    public AgilityUnmet? Agility { get; init; }
}
