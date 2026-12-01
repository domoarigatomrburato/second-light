using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>The file names the route plans know by heart: ReShade's proxy names, each route's add-ons, and what a hand-installed OptiScaler brings.</summary>
internal static class PlanNames
{
    /// <summary>ReShade's settings file, beside the executable.</summary>
    public const string ReShadeIni = "ReShade.ini";

    /// <summary>The bridge's settings file, beside the executable.</summary>
    public const string BridgeConfig = "dlss5-bridge.cfg";

    /// <summary>ReShade's preset, beside the executable: the techniques it runs, in order.</summary>
    public const string ReShadePreset = "ReShadePreset.ini";

    /// <summary>The feeder's settings file, beside the executable.</summary>
    public const string FeederConfig = "dlss5-feed.cfg";

    /// <summary>The 64-bit ReShade's settings in the feeder's helper folder: add-ons only.</summary>
    public const string HelperReShadeIni = KnownFiles.HelperFolder + "/" + ReShadeIni;

    /// <summary>Where ReShade finds shaders, below the executable's folder.</summary>
    public const string Shaders = "reshade-shaders/Shaders";

    /// <summary>Where ReShade finds textures, below the executable's folder.</summary>
    public const string Textures = "reshade-shaders/Textures";

    /// <summary>Every name ReShade loads as beside an executable: the five of "ReShade loads as", and Direct3D 9's.</summary>
    public static IReadOnlyList<string> ReShadeProxies { get; } = [.. Enum.GetValues<ReShadeProxy>().Select(proxy => proxy.FileName()), KnownFiles.D3d9];

    /// <summary>What a hand-installed OptiScaler brings beside its DLL: its settings and its forwarder.</summary>
    public static IReadOnlyList<string> OptiScalerCompanions { get; } = [KnownFiles.OptiScalerIni, KnownFiles.OptiScalerForwarder];

    /// <summary>The names OptiScaler loads as, in the order a blank choice tries them (routes.md, "The OptiScaler proxy name").</summary>
    public static IReadOnlyList<string> OptiScalerProxies { get; } = [.. Enum.GetValues<OptiScalerProxy>().Select(proxy => proxy.FileName())];

    /// <summary>What OptiScaler releases before 0.9 left beside the executable, which its own setup says conflict with a newer one.</summary>
    public static IReadOnlyList<string> OptiScalerLeftovers { get; } = ["nvapi64.dll", "nvngx.dll", "OptiScaler.asi", "Remove OptiScaler.bat", "Remove_OptiScaler.bat"];

    /// <summary>Every name the person's own frame generation files go in under, on any of their sets.</summary>
    public static IReadOnlyList<string> OwnFrameGenerationNames { get; } =
        [.. Enum.GetValues<OwnFrameGeneration>().SelectMany(files => files.FileNames()).Distinct(StringComparer.OrdinalIgnoreCase)];

    // routes.md, "Route-switch purging": each route's own add-ons.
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

    /// <summary>Every name the purge can take out, on any route: what the survey looks at.</summary>
    public static IReadOnlyList<string> AllAddOns { get; } = [.. _addOns.SelectMany(row => row.Files), KnownFiles.RenodxAddon, KnownFiles.OldBridgeAddon];

    /// <summary><paramref name="route"/>'s own add-ons, as the purge table lists them: what its plan places and every other route's takes out.</summary>
    public static IReadOnlyList<string> AddOnsOf(RouteId route) => Array.Find(_addOns, row => row.Route == route).Files ?? [];

    /// <summary>The add-ons an install of <paramref name="route"/> takes out of ReShade's reach: every other route's, <c>renodx-dlss5</c> where the route does not load it, and the older bridge add-on.</summary>
    public static IReadOnlyList<string> PurgedOn(RouteId route) =>
        [
            .. _addOns.Where(row => row.Route != route).SelectMany(row => row.Files),
            .. _withoutRenodx.Contains(route) ? [KnownFiles.RenodxAddon] : Array.Empty<string>(),
            KnownFiles.OldBridgeAddon,
        ];
}
