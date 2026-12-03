using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Executables;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Routes;

/// <summary>What the components a route needs depend on, as the game was read.</summary>
/// <param name="Api">The graphics API in use: the person's choice, else what the executable said.</param>
/// <param name="Runtimes">What the game ships of its own.</param>
/// <param name="IsReEngine">A Capcom RE Engine game (its marker file is in the folder), which needs REFramework first.</param>
/// <param name="ExecutableName">The executable's file name, for the games known to need DXVK.</param>
public sealed record RouteFacts(GraphicsApi Api, GameRuntimes Runtimes, bool IsReEngine, string ExecutableName)
{
    /// <summary>The architecture, read or set by hand; null when not known.</summary>
    public required Bitness? Bitness { get; init; }

    /// <summary>Whether the executable's architecture could be read; when not, the person sets it.</summary>
    public required bool ArchitectureRead { get; init; }

    /// <summary>How many executables the folder holds that could be the game.</summary>
    public required int Executables { get; init; }

    /// <summary>The names of the game's own DLSS runtimes (<c>nvngx_dlss.dll</c>, <c>nvngx_dlssg.dll</c>, ...) that sit in the install folder, beside the executable.</summary>
    public required IReadOnlySet<string> OwnBesideExecutable { get; init; }

    /// <summary>The executable imports one of the multi-frame-generation loader's names that no other mod uses.</summary>
    public required bool LoaderNameFree { get; init; }

    /// <summary>The card and the driver, as the routes and the install read them; null when they could not be read.</summary>
    public required GpuFacts? Gpu { get; init; }

    /// <summary>
    /// The facts of <paramref name="game"/> as the library read it, with what the game ships and the card. The
    /// architecture counts as read when the executable said it: a protected one's is the person's choice
    /// (<see cref="ExecutableFacts.WithChoices"/>), and an unprotected one without it was not read.
    /// </summary>
    /// <param name="game">The game: its API, its executable and its candidates, its architecture.</param>
    /// <param name="runtimes">What it ships of its own.</param>
    /// <param name="gpu">The card and the driver; null when they could not be read.</param>
    /// <param name="files">What its folder says besides: an RE Engine game, a loader name free.</param>
    public static RouteFacts Of(GameEntry game, GameRuntimes runtimes, GpuFacts? gpu, RouteFolderFacts files)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(files);
        string executable = game.Executable ?? "";
        return new(game.Api, runtimes, files.IsReEngine, PathParts.FileName(executable))
        {
            Bitness = game.Bitness,
            ArchitectureRead = !game.Protected && game.Bitness is not null,
            Executables = game.Candidates.Count,
            OwnBesideExecutable = PathParts.RelativeParts(game.Folder, game.InstallFolder ?? PathParts.Above(executable, 1) ?? "") is { } below
                ? OwnIn(runtimes.DlssEvidence, string.Join('/', below))
                : new HashSet<string>(),
            LoaderNameFree = files.LoaderNameFree,
            Gpu = gpu,
        };
    }

    /// <summary>
    /// The names of the files among <paramref name="evidence"/> (relative to the game folder) that sit in
    /// <paramref name="installFolder"/> (relative to it, <c>/</c> separated, empty for the game folder itself).
    /// </summary>
    internal static IReadOnlySet<string> OwnIn(IEnumerable<string> evidence, string installFolder) =>
        new HashSet<string>(
            evidence.Select(RecordPaths.Key).Where(path => string.Equals(RecordPaths.Key(Path.GetDirectoryName(path) ?? ""), installFolder, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName)!,
            StringComparer.OrdinalIgnoreCase);
}

/// <summary>What a game's folder says about the routes, besides what the library keeps.</summary>
/// <param name="IsReEngine">A Capcom RE Engine game (see <see cref="Library.Protection.ReEngine.IsReEngine"/>).</param>
/// <param name="LoaderNameFree">The executable imports one of the multi-frame-generation loader's names that no other mod uses.</param>
public sealed record RouteFolderFacts(bool IsReEngine, bool LoaderNameFree);

/// <summary>Which catalog components a route installs, from the route, the game, and the options only the install knows.</summary>
public static class RouteComponents
{
    // The executables known by name. These close themselves the moment a ReShade DLL hooks Direct3D 11.
    private static readonly string[] _needDxvk = ["mgsvtpp.exe", "mgsvmgo.exe", "mgsgzs.exe"];

    // These close themselves when renodx-dlss hooks neural rendering at start, and run once it is switched on from the
    // overlay (#808, #886: Mafia II: Definitive Edition, two reports, the same fix by hand).
    private static readonly string[] _startHookOff = ["mafia ii definitive edition.exe"];

    private static readonly Dictionary<string, int> _catalogOrder = ComponentCatalog.Ids.Select((id, at) => (id, at)).ToDictionary(row => row.id, row => row.at, StringComparer.Ordinal);

    /// <summary>
    /// The components <paramref name="route"/> installs, in catalog order: what every ReShade
    /// route installs, the route's own parts, DXVK when the game goes through it, REFramework on an RE
    /// Engine game; an id with no catalog row (the person's own frame generation files) after every one that has. Only the
    /// settings the route shows for this game are read (<see cref="ShownSettings"/>).
    /// </summary>
    /// <param name="route">The chosen route.</param>
    /// <param name="facts">The game as read.</param>
    /// <param name="settings">The person's settings for the game, as a record keeps them.</param>
    public static IReadOnlyList<string> For(RouteId route, RouteFacts facts, RouteSettings settings) =>
        Of(route, facts, ShownSettings.Reset(route, facts, settings));

    /// <summary>The components <paramref name="route"/> installs, as <see cref="For"/> says, for settings already as the route reads them.</summary>
    /// <param name="route">The chosen route.</param>
    /// <param name="facts">The game as read.</param>
    /// <param name="read">The settings as the route reads them (<see cref="ShownSettings.Reset"/>).</param>
    public static IReadOnlyList<string> Of(RouteId route, RouteFacts facts, RouteSettings read)
    {
        ArgumentNullException.ThrowIfNull(facts);
        HashSet<string> ids = [ComponentIds.Dlssnr, .. Own(route, facts, read)];
        if (IsReShadeRoute(route))
        {
            ids.UnionWith(EveryReShadeRoute(route, facts, read));
        }

        if (UsesDxvk(route, facts, read.Dxvk))
        {
            _ = ids.Add(ComponentIds.Dxvk);
        }

        if (UsesReframework(route, facts))
        {
            _ = ids.Add(ComponentIds.Reframework);
        }

        return [.. ids.OrderBy(CatalogOrder).ThenBy(id => id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The provider the feeder gets: the choice, LumeniteFX's kernel by default; VORT on an OpenGL game, where
    /// LumeniteFX reads no motion. <see cref="MotionProvider.QuantMotion"/> stays itself: the install refuses it.
    /// </summary>
    public static MotionProvider ProviderFor(GraphicsApi api, MotionProvider? provider) => provider switch
    {
        null or MotionProvider.LumeniteKernel => api == GraphicsApi.OpenGL ? MotionProvider.Vort : MotionProvider.LumeniteKernel,
        { } chosen => chosen,
    };

    /// <summary>Whether the executable, by name or Windows path, is one known to close itself on a ReShade DLL, which DXVK serves by default.</summary>
    public static bool NeedsDxvk(string executableName) => Known(_needDxvk, executableName);

    /// <summary>Whether the executable, by name or Windows path, is one known to close itself when ShortFuse's add-on hooks neural rendering at start.</summary>
    internal static bool StartsHookOff(string executableName) => Known(_startHookOff, executableName);

    /// <summary>
    /// Whether the feeder runs NGX in its own 64-bit host process, in the helper folder: a game that is not 64-bit, or the
    /// helper process asked for on a 64-bit one (routes.md, the feeder row: "the split layout").
    /// </summary>
    internal static bool SplitsFeeder(RouteId route, RouteFacts facts, RouteSettings read) =>
        route == RouteId.Feeder && (facts.Bitness != Bitness.Bits64 || read.HelperProcess);

    /// <summary>
    /// Whether "keep the game's own" leaves runtime <paramref name="file"/> out: the game's own sits beside the executable and is
    /// kept. In the feeder's split layout NGX runs in the host, which always gets one; the game's file stays untouched either way.
    /// </summary>
    internal static bool KeepsGameOwn(RouteId route, RouteFacts facts, RouteSettings read, string file) =>
        read.KeepGameDlss && facts.OwnBesideExecutable.Contains(file) && !SplitsFeeder(route, facts, read);

    /// <summary>Whether <paramref name="route"/> installs REFramework first: on an RE Engine game, every route but remix (library.md, "RE Engine").</summary>
    internal static bool UsesReframework(RouteId route, RouteFacts facts) => facts.IsReEngine && route != RouteId.Remix;

    /// <summary>Whether <paramref name="route"/> installs ReShade: every route but OptiScaler and remix.</summary>
    internal static bool IsReShadeRoute(RouteId route) => RouteTraits.Of(route).LoadsReShade;

    /// <summary>Whether <paramref name="route"/> places <c>nvngx_dlss.dll</c> on the game: not upstream, uplift and remix, which run the network themselves; on OptiScaler only for a game redirected from FSR or XeSS, since one with DLSS keeps its own.</summary>
    internal static bool PlacesDlss(RouteId route, RouteFacts facts) =>
        !RouteTraits.Of(route).RunsNetworkItself && (route != RouteId.OptiScaler || !facts.Runtimes.OwnDlss);

    /// <summary>Whether <paramref name="route"/> places <c>nvngx_dlss.dll</c> on this game: it places DLSS, and the game does not keep its own.</summary>
    internal static bool PlacesDlssFile(RouteId route, RouteFacts facts, RouteSettings read) =>
        PlacesDlss(route, facts) && !KeepsGameOwn(route, facts, read, KnownFiles.Dlss);

    /// <summary>Whether the game can have ray reconstruction on <paramref name="route"/>: a ReShade route, on a game shipping <c>nvngx_dlssd.dll</c>.</summary>
    internal static bool OffersRayReconstruction(RouteId route, RouteFacts facts) => IsReShadeRoute(route) && facts.Runtimes.ShipsRayReconstruction;

    /// <summary>
    /// Whether the game can have RTX 40 multi-frame generation on <paramref name="route"/>: a ReShade route, an RTX 40
    /// card, the game's own DLSS frame generation, a loader name the executable imports and nothing else uses, on
    /// Direct3D 12 or Vulkan.
    /// </summary>
    internal static bool OffersMultiFrameGeneration(RouteId route, RouteFacts facts) =>
        IsReShadeRoute(route)
        && facts.Gpu?.Card?.Sm == CardNames.Rtx40
        && facts.Runtimes.ShipsFrameGeneration
        && facts.LoaderNameFree
        && facts.Api is GraphicsApi.DX12 or GraphicsApi.Vulkan;

    /// <summary>Whether <paramref name="route"/> places Krish's <c>renodx-dlss5</c> add-on, whose build the person can choose: the routes whose own components hold it.</summary>
    internal static bool PlacesKrishRenodx(RouteId route) => RouteTraits.Of(route).PlacesKrishRenodx;

    /// <summary>Whether <paramref name="route"/> loads a renodx add-on: Krish's <c>renodx-dlss5</c>, or ShortFuse's <c>renodx-dlss</c>.</summary>
    internal static bool LoadsAnyRenodx(RouteId route) => PlacesKrishRenodx(route) || route == RouteId.Renodx;

    // An id's place in the catalog; one with no catalog row after every one that has.
    private static int CatalogOrder(string id) => _catalogOrder.GetValueOrDefault(id, int.MaxValue);

    private static IEnumerable<string> Own(RouteId route, RouteFacts facts, RouteSettings read) => route switch
    {
        RouteId.Native => [ComponentIds.Renodx],
        RouteId.Upstream => [ComponentIds.Upstream],
        RouteId.Bridge => [ComponentIds.Bridge, ComponentIds.Renodx],
        RouteId.Feeder => [ComponentIds.Feeder, ComponentIds.Renodx, ComponentIds.ShaderHeaders, .. ProviderShaders(ProviderFor(facts.Api, read.MotionProvider))],

        // Frame generation unless the game has its own beside the executable and "keep" is on.
        RouteId.Standalone =>
            [ComponentIds.Standalone, ComponentIds.ShaderHeaders, ComponentIds.Vort, .. KeepsGameOwn(route, facts, read, KnownFiles.FrameGeneration) ? Array.Empty<string>() : [ComponentIds.Dlssg]],
        RouteId.Renodx => [ComponentIds.RenodxSf],
        RouteId.Uplift => [ComponentIds.Uplift],

        RouteId.OptiScaler =>
        [
            ComponentIds.OptiScaler,
            .. PlacesDlss(route, facts) ? [ComponentIds.Dlss] : Array.Empty<string>(),
            .. read.OwnFrameGeneration is null ? Array.Empty<string>() : [ComponentIds.OwnFrameGeneration],
        ],
        _ => read.SwapRemixRuntime ? [ComponentIds.RemixRuntime] : [],
    };

    // Providers 0 and 1 are shaders the person installs, and 5 is the feeder's own. QuantMotion is refused
    // before anything is gathered, and installs nothing.
    private static IEnumerable<string> ProviderShaders(MotionProvider provider) => provider switch
    {
        MotionProvider.LumeniteKernel => [ComponentIds.Lumenite],
        MotionProvider.Vort => [ComponentIds.Vort],
        MotionProvider.Generic or MotionProvider.Launchpad or MotionProvider.BuiltIn or MotionProvider.QuantMotion => [],
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "not a motion-vector provider"),
    };

    // Ray reconstruction and multi-frame generation are read reset: on only where the game offers them.
    private static IEnumerable<string> EveryReShadeRoute(RouteId route, RouteFacts facts, RouteSettings read)
    {
        yield return ComponentIds.ReShade;
        if (PlacesDlssFile(route, facts, read))
        {
            yield return ComponentIds.Dlss;
        }

        if (read.RayReconstructionLabel is not null)
        {
            yield return ComponentIds.Dlssd;
        }

        if (read.MultiFrameGeneration)
        {
            yield return ComponentIds.Mfg;
            yield return ComponentIds.AsiLoader;
        }
    }

    /// <summary>
    /// Whether the game goes through DXVK on <paramref name="route"/> with the DXVK box at <paramref name="box"/>: on
    /// native, bridge and the feeder only, forced for Direct3D 9 and 8, by the box for 11. A game known to need it
    /// keeps it by default whatever API was set by hand: the detected one decides.
    /// </summary>
    internal static bool UsesDxvk(RouteId route, RouteFacts facts, bool? box) =>
        (RouteTraits.Of(route).OffersDxvk && facts.Api is GraphicsApi.DX9 or GraphicsApi.DX8)
        || (OffersDxvkBox(route, facts) && (box ?? NeedsDxvk(facts.ExecutableName)));

    /// <summary>
    /// Whether the DXVK box shows on <paramref name="route"/>: a route that offers DXVK, on Direct3D 11 or a game known to need
    /// it; never on Direct3D 9 or 8, where DXVK is forced and the box would change nothing.
    /// </summary>
    internal static bool OffersDxvkBox(RouteId route, RouteFacts facts) =>
        RouteTraits.Of(route).OffersDxvk
        && facts.Api is not (GraphicsApi.DX9 or GraphicsApi.DX8)
        && (facts.Api == GraphicsApi.DX11 || NeedsDxvk(facts.ExecutableName));

    // The executable's file name, path stripped, among names, any case.
    private static bool Known(string[] names, string executableName)
    {
        ArgumentNullException.ThrowIfNull(executableName);
        return names.Contains(PathParts.FileName(executableName), StringComparer.OrdinalIgnoreCase);
    }
}
