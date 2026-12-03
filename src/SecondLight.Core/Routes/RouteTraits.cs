namespace SecondLight.Core.Routes;

/// <summary>
/// What is fixed per route, one row each; a decision that also reads the game stays with its owner.
/// </summary>
/// <param name="Id">The stable id records and settings store.</param>
/// <param name="Name">The name a person reads; a product name, so not translated.</param>
/// <param name="LoadsReShade">The route installs ReShade: every route but OptiScaler and remix.</param>
/// <param name="PlacesKrishRenodx">The route's own components hold Krish's <c>renodx-dlss5</c>, whose build the person can choose.</param>
/// <param name="OffersDxvk">The route can put the game through DXVK.</param>
/// <param name="RunsNetworkItself">The route runs the network itself, so it never places <c>nvngx_dlss.dll</c>.</param>
/// <param name="Reliability">The route's level before the game's API and architecture lower it.</param>
/// <param name="PlainFitKey">The fit note that never changes with the game or the card; null where it does.</param>
internal sealed record RouteTraits(
    string Id,
    string Name,
    bool LoadsReShade,
    bool PlacesKrishRenodx,
    bool OffersDxvk,
    bool RunsNetworkItself,
    RouteReliability Reliability,
    string? PlainFitKey)
{
    public static IReadOnlyDictionary<RouteId, RouteTraits> All { get; } = new Dictionary<RouteId, RouteTraits>
    {
        [RouteId.Native] = new("native", "native", LoadsReShade: true, PlacesKrishRenodx: true, OffersDxvk: true, RunsNetworkItself: false, RouteReliability.Stable, "RouteFitNative"),
        [RouteId.Upstream] = new("upstream", "neural-upstream", LoadsReShade: true, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: true, RouteReliability.Beta, null),
        [RouteId.OptiScaler] = new("optiscaler", "optiscaler", LoadsReShade: false, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: false, RouteReliability.Beta, null),
        [RouteId.Bridge] = new("bridge", "bridge", LoadsReShade: true, PlacesKrishRenodx: true, OffersDxvk: true, RunsNetworkItself: false, RouteReliability.Beta, null),
        [RouteId.Feeder] = new("feeder", "feeder", LoadsReShade: true, PlacesKrishRenodx: true, OffersDxvk: true, RunsNetworkItself: false, RouteReliability.Stable, null),
        [RouteId.Standalone] = new("standalone", "standalone-dlssnr", LoadsReShade: true, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: false, RouteReliability.Experimental, "RouteFitStandalone"),
        [RouteId.Renodx] = new("renodx", "renodx-dlss", LoadsReShade: true, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: false, RouteReliability.Experimental, "RouteFitRenodx"),
        [RouteId.Uplift] = new("uplift", "gitc-uplift", LoadsReShade: true, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: true, RouteReliability.Experimental, "RouteFitUplift"),
        [RouteId.Remix] = new("remix", "remix", LoadsReShade: false, PlacesKrishRenodx: false, OffersDxvk: false, RunsNetworkItself: true, RouteReliability.Beta, "RouteFitRemix"),
    };

    public static RouteTraits Of(RouteId route) => All[route];
}
