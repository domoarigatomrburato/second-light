using SecondLight.Core.Gpu;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Games;

/// <summary>
/// One game as the service read it, writing nothing and asking nothing of the network: the entry, the card, the folder's record,
/// what the game ships of its own read with that record, the facts the routes read, and the route offer. A game with no
/// executable has no runtimes, facts nor offer; its entry says why it cannot be set up.
/// </summary>
/// <remarks>No shared results are read: Core has no reader of a cached list yet, so the offer is made without them.</remarks>
public sealed record GameView
{
    /// <summary>The game, as the library read it.</summary>
    public required GameEntry Entry { get; init; }

    /// <summary>The card and the driver, as read once per service.</summary>
    public required GpuFacts Gpu { get; init; }

    /// <summary>The record in the install folder: null when there is none; unreadable (newer, damaged, locked) with its problem.</summary>
    public required RecordedInstall? Record { get; init; }

    /// <summary>What the game ships of its own, the files the record lists as ours left out; null with no executable.</summary>
    public required GameRuntimes? Runtimes { get; init; }

    /// <summary>The game and the card as the routes read them; null with no executable.</summary>
    public required RouteFacts? Facts { get; init; }

    /// <summary>The routes offered and the one recommended; null with no executable.</summary>
    public required RouteChoice? Offer { get; init; }

    /// <summary>The folder holding the record and the files an install places, full: the executable's unless an earlier install wrote elsewhere.</summary>
    public required string InstallFolder { get; init; }

    /// <summary>Whether a DLSS 5 install of ours finished in the folder; a record the DLSS update alone wrote is none.</summary>
    public bool Installed => InstallReplay.HoldsDlss5(Record);

    /// <summary>
    /// Whether the folder holds an installed record set up with a route or settings this version no longer knows: the game is
    /// installed, route unknown; it uninstalls exactly, and an install over it is refused.
    /// </summary>
    public bool RouteUnknown => InstallReplay.IsUnknown(Record);

    /// <summary>The library's verdict on a game with no executable, as phase 1 refuses with it; null when the game was read whole.</summary>
    internal InstallCheck? Unready => Facts is null ? RouteRefusals.UnsupportedGame(Entry) : null;
}

/// <summary>An install the caller asks of a game, filled from its view; the service fills in the rest.</summary>
public sealed record GameInstall
{
    /// <summary>The game, as read.</summary>
    public required GameView Game { get; init; }

    /// <summary>The route chosen: one the view's offer lists as usable.</summary>
    public required RouteId Route { get; init; }

    /// <summary>The person's settings; only those the route shows for the game are read.</summary>
    public RouteSettings Settings { get; init; } = RouteSettings.Default;

    /// <summary>"Install anyway" on a card DLSS cannot run on: a one-off, never kept.</summary>
    public bool IgnoreGpuMismatch { get; init; }

    /// <summary>Whether the caller offers "install anyway" (the window does, the command line does not): a card refusal points to it only then.</summary>
    public bool OffersInstallAnyway { get; init; } = true;
}

/// <summary>What the service asks of the views it was given.</summary>
internal static class GameViews
{
    /// <summary>"Check versions"' request of each game of <paramref name="games"/> that has facts: a game with no executable has nothing to install again.</summary>
    public static IReadOnlyList<VersionCheckRequest> VersionChecks(IReadOnlyList<GameView> games) =>
        [.. games.Where(game => game.Facts is not null).Select(game => new VersionCheckRequest(game.InstallFolder, game.Facts!))];
}
