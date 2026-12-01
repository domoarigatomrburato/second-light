using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;

namespace SecondLight.Core.Routes;

/// <summary>
/// Each route's own add-ons (routes.md, "Route-switch purging"), from the components' own names: what a route's plan
/// places, what every other route's takes out, and the add-ons the tool knows as its own.
/// </summary>
internal static class RouteAddOns
{
    private static readonly (RouteId Route, string[] Files)[] _addOns =
    [
        (RouteId.Feeder, [FeederRelease.Addon64, FeederRelease.Addon32, FeederRelease.HelperAddon]),
        (RouteId.Bridge, [KnownFiles.BridgeAddon]),
        (RouteId.Renodx, [KnownFiles.ShortFuseAddon]),
        (RouteId.Upstream, [ReleaseComponents.UpstreamAsset]),
        (RouteId.Standalone, [StandaloneComponent.StandaloneAddon, StandaloneComponent.StandaloneForwarder]),
        (RouteId.Uplift, [ListedComponents.UpliftAddon64, ListedComponents.UpliftAddon32, ListedComponents.UpliftHelper]),
    ];

    // The routes that take renodx-dlss5 out as well: those that do not place it, but optiscaler, whose folder runs no ReShade
    // of ours to load it.
    private static readonly RouteId[] _withoutRenodx = [.. Enum.GetValues<RouteId>().Where(route => !RouteComponents.PlacesKrishRenodx(route) && route != RouteId.OptiScaler)];

    /// <summary>Every name the purge can take out, on any route: each route's own, <c>renodx-dlss5</c> and the older bridge add-on.</summary>
    public static IReadOnlyList<string> All { get; } = [.. _addOns.SelectMany(row => row.Files), KnownFiles.RenodxAddon, KnownFiles.OldBridgeAddon];

    /// <summary><paramref name="route"/>'s own add-ons, as the purge table lists them: what its plan places and every other route's takes out.</summary>
    public static IReadOnlyList<string> Of(RouteId route) => Array.Find(_addOns, row => row.Route == route).Files ?? [];

    /// <summary>The add-ons an install of <paramref name="route"/> takes out of ReShade's reach: every other route's, <c>renodx-dlss5</c> where the route does not load it, and the older bridge add-on.</summary>
    public static IReadOnlyList<string> PurgedOn(RouteId route) =>
        [
            .. _addOns.Where(row => row.Route != route).SelectMany(row => row.Files),
            .. _withoutRenodx.Contains(route) ? [KnownFiles.RenodxAddon] : Array.Empty<string>(),
            KnownFiles.OldBridgeAddon,
        ];
}
