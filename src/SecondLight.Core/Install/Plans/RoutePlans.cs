using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What a route plan is built for: the folders, the game, the route and the person's settings.</summary>
/// <param name="GameFolder">The game folder, full: the boundary of the plan.</param>
/// <param name="InstallFolder">The install folder (the executable's), full.</param>
/// <param name="Executable">The game's executable, relative to the game folder.</param>
/// <param name="Facts">
/// The game and the card as the routes read them. Where the game keeps its own DLSS runtimes comes from its runtimes, which
/// must be read with the folder's record: the runtime reader leaves out the files the record lists as ours.
/// </param>
/// <param name="Components">The components the route installs (<see cref="RouteComponents.Of"/>): what the gather fetches.</param>
/// <param name="Executables">The executable file names the record names.</param>
/// <param name="Replay">
/// The chosen route, the person's settings as the route reads them for the game (<see cref="ShownSettings.Reset"/>), and the
/// game's facts as the record says them.
/// </param>
/// <param name="ToolVersion">The build installing.</param>
internal sealed record PlanRequest(
    string GameFolder,
    string InstallFolder,
    string Executable,
    RouteFacts Facts,
    IReadOnlyList<string> Components,
    IReadOnlyList<string> Executables,
    InstallReplay Replay,
    string ToolVersion)
{
    /// <summary>The chosen route.</summary>
    public RouteId Route => Replay.Route;

    /// <summary>The person's settings as the route reads them for the game (<see cref="ShownSettings.Reset"/>).</summary>
    public RouteSettings Read => Replay.Choices;
}

/// <summary>
/// The <see cref="InstallPlan"/> of a route, as a function of the request, the folder as surveyed and the files source: the
/// one plan the preview prints and the transaction runs (routes.md, "What each route installs"). Groups come in a fixed
/// order: what is taken out of the way, the compiler, DXVK, REFramework, ReShade, its settings, the runtimes, the route's own
/// files, the route's own settings file, the RTX 40 multi-frame generation unlock, the graphics preference.
/// </summary>
internal static class RoutePlans
{
    /// <summary>The plan of <paramref name="request"/>'s route over the folder <paramref name="survey"/> read, placing <paramref name="files"/>' bytes.</summary>
    public static InstallPlan For(PlanRequest request, FolderSurvey survey, PlanFiles files)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(survey);
        ArgumentNullException.ThrowIfNull(files);
        PlanDraft draft = new(request, survey, files);
        if (draft.Needs(ComponentIds.ReShade))
        {
            ReShadeBase.Add(draft, OwnIni(draft));
        }

        Own(draft);
        MultiFrameGeneration.Add(draft);
        draft.Group("PlanStepPreference", Preference(draft));
        return draft.Plan();
    }

    // The route's own keys in ReShade.ini.
    private static Action<IniText>? OwnIni(PlanDraft draft) => draft.Request.Route switch
    {
        RouteId.Renodx => ShortFuseRoute.Ini(draft),
        RouteId.Feeder => FeederConfigs.Ini(draft),
        RouteId.Standalone or RouteId.Uplift => ReShadeIni.SearchPaths,
        _ => null,
    };

    // The route's own files, then its own settings file.
    private static void Own(PlanDraft draft)
    {
        switch (draft.Request.Route)
        {
            case RouteId.Native:
                draft.Group("PlanStepRenodx", [Renodx(draft)]);
                break;
            case RouteId.Upstream:
                draft.Group("PlanStepUpstream", AddOns(draft, ComponentIds.Upstream));
                draft.Notes.AddRange([Texts.Text("PlanNoteUpstreamCadence"), Texts.Text("PlanNoteUpstreamDarker")]);
                break;
            case RouteId.Bridge:
                draft.Group("PlanStepBridge", [.. AddOns(draft, ComponentIds.Bridge), Renodx(draft)]);
                draft.Group("PlanStepBridgeConfig", [BridgeConfig.Of(draft)]);
                break;
            case RouteId.Renodx:
                draft.Group("PlanStepRenodxSf", AddOns(draft, ComponentIds.RenodxSf));
                break;
            case RouteId.Uplift:
                UpliftRoute.Add(draft, AddOns(draft, ComponentIds.Uplift));
                break;
            default:
                Routed(draft);
                break;
        }
    }

    // The routes whose own groups their own class adds.
    private static void Routed(PlanDraft draft)
    {
        switch (draft.Request.Route)
        {
            case RouteId.Feeder:
                FeederRoute.Add(draft);
                break;
            case RouteId.Standalone:
                StandaloneRoute.Add(draft);
                break;
            case RouteId.OptiScaler:
                OptiScalerRoute.Add(draft);
                break;
            case RouteId.Remix:
                RemixRoute.Add(draft);
                break;
        }
    }

    /// <summary>
    /// routes.md, the native, bridge and feeder rows: Krish's add-on beside the runtimes, or the person's own file in its place.
    /// </summary>
    internal static PlaceFile Renodx(PlanDraft draft) => draft.Place(draft.Runtime(KnownFiles.RenodxAddon), ComponentIds.Renodx, KnownFiles.RenodxAddon);

    /// <summary>
    /// The route's own add-ons beside the executable, named as the purge table names them, so placing and purging agree; the
    /// gather keeps each under that name.
    /// </summary>
    internal static IEnumerable<PlanStep> AddOns(PlanDraft draft, string id) =>
        RouteAddOns.Of(draft.Request.Route).Select(name => draft.Place(draft.Survey.Beside(name), id, name));

    private static IReadOnlyList<PlanStep> Preference(PlanDraft draft) =>
        draft.Request.Facts.Gpu is { } gpu ? GraphicsPreferenceSteps.Of(gpu, draft.Read.UseNvidiaCard, [draft.Request.Executable, .. Helpers(draft)]) : [];

    // install.md, "The Windows graphics preference": the helpers a route runs besides the game.
    private static IEnumerable<string> Helpers(PlanDraft draft) => draft.Request.Route switch
    {
        RouteId.Uplift => UpliftRoute.Helpers(draft),
        _ => [],
    };
}

/// <summary>A plan being built: its groups in order, and what its header will say.</summary>
internal sealed class PlanDraft(PlanRequest request, FolderSurvey survey, PlanFiles files)
{
    private readonly List<PlanGroup> _groups = [];

    // The components the plan takes bytes of: with those it keeps, the ones the header records.
    private readonly HashSet<string> _placed = [with(StringComparer.Ordinal)];

    // The components the gather fetches for the request: the one list the plan's steps ask, so the two cannot disagree.
    private readonly HashSet<string> _components = [with(StringComparer.Ordinal), .. request.Components];

    public PlanRequest Request => request;

    /// <summary>The settings as the route reads them: those it hides back at their defaults.</summary>
    public RouteSettings Read => request.Read;

    public FolderSurvey Survey => survey;

    public PlanFiles Files => files;

    /// <summary>The feeder's split layout: NGX in its host process, in the helper folder.</summary>
    public bool Splits { get; } = RouteComponents.SplitsFeeder(request.Route, request.Facts, request.Read);

    // The folder, relative to the game folder, where the route puts NVIDIA's runtimes and the add-on that calls them.
    private readonly string _runtimeFolder = RuntimeFolder(request, survey);

    /// <summary>The path of NVIDIA's runtime <paramref name="name"/> (or the add-on calling it), in the route's runtime folder.</summary>
    public string Runtime(string name) => FolderSurvey.Join(_runtimeFolder, name);

    public List<string> Notes { get; } = [];

    public List<string> Warnings { get; } = [];

    public List<string> Skipped { get; } = [];

    /// <summary>Versions the plan records over the gathered ones: a component it keeps from the previous install.</summary>
    public Dictionary<string, string> Components { get; } = [with(StringComparer.Ordinal)];

    /// <summary>Whether the route installs component <paramref name="id"/> on this game with these settings: whether the gather fetched it.</summary>
    public bool Needs(string id) => _components.Contains(id);

    /// <summary>A group of <paramref name="steps"/> named by the text <paramref name="name"/>; none when there are no steps.</summary>
    public void Group(string name, IEnumerable<PlanStep> steps)
    {
        PlanStep[] all = [.. steps];
        if (all.Length > 0)
        {
            _groups.Add(new(Texts.Text(name), all));
        }
    }

    /// <summary>
    /// What the previous install placed of component <paramref name="id"/> among <paramref name="paths"/>, kept: each path it
    /// listed and did not move aside, at the version it recorded when it keeps anything.
    /// </summary>
    public KeepEntry[] KeepPrevious(string id, IEnumerable<string> paths)
    {
        KeepEntry[] kept = [.. paths.Where(path => survey.Previous.Contains(path) && !survey.MovedAside.Contains(path)).Select(path => new KeepEntry(path))];
        if (kept.Length > 0 && survey.PreviousComponents.GetValueOrDefault(id) is { } label)
        {
            Components[id] = label;
        }

        return kept;
    }

    /// <summary>A file of component <paramref name="id"/> placed at <paramref name="path"/>.</summary>
    public PlaceFile Place(string path, string id, string file)
    {
        PlacedBytes bytes = Bytes(id, file);
        return new(path, EntryClass.Component, bytes.Facts, bytes.Source);
    }

    /// <summary>The bytes of <paramref name="file"/> of component <paramref name="id"/>, which the plan places: its version goes in the header.</summary>
    public PlacedBytes Bytes(string id, string file)
    {
        _ = _placed.Add(id);
        return files.Of(id, file);
    }

    // The gathered versions of the components the plan places, file by file or by a pattern, with those it keeps from the
    // previous install over them: the record lists what this install placed, which a later pattern's coverage reads, and a
    // component gathered and not placed (an extra skipped, a loader already there, a swap not needed) is not recorded.
    private Dictionary<string, string> Versions()
    {
        HashSet<string> placed = [with(StringComparer.Ordinal), .. _placed, .. _groups.SelectMany(group => group.Steps).OfType<PlacePattern>().Select(pattern => pattern.Component)];
        Dictionary<string, string> versions = new(files.Versions.Where(gathered => placed.Contains(gathered.Key)), StringComparer.Ordinal);
        foreach ((string id, string label) in Components)
        {
            versions[id] = label;
        }

        return versions;
    }

    // The feeder's helper folder in its split layout, where NGX runs in its host process; uplift's own folder (on RTX 50
    // NVIDIA's DLSS loads a nvngx_dlssnr.dll beside the executable first, and the add-on cannot use that copy); Remix's .trex
    // folder, where its runtime loads NGX; else the install folder.
    private static string RuntimeFolder(PlanRequest request, FolderSurvey survey) => request.Route switch
    {
        _ when RouteComponents.SplitsFeeder(request.Route, request.Facts, request.Read) => survey.Beside(RecordNames.HelperFolder),
        RouteId.Uplift => survey.Beside(UpliftRoute.RuntimeFolder),
        RouteId.Remix when survey.RemixFolder is { } trex => trex,
        _ => survey.InstallFolder,
    };

    /// <summary>
    /// The plan, each path named once: a path a step places is not also moved aside, since placing backs up whatever is there
    /// that is not ours (DXVK's names, a ReShade under the name ReShade now loads as).
    /// </summary>
    public InstallPlan Plan() => new(
        request.GameFolder,
        request.InstallFolder,
        new PlanHeader(
            request.ToolVersion,
            request.Executables,
            request.Replay,
            Versions(),
            [.. files.Notes, .. Notes],
            [.. files.Warnings, .. Warnings],
            [.. files.Skipped, .. Skipped]),
        Placing());

    // The groups with every move aside of a path the plan places taken out, and a group left empty dropped.
    private List<PlanGroup> Placing()
    {
        HashSet<string> placed = [with(StringComparer.OrdinalIgnoreCase), .. _groups.SelectMany(group => group.Steps).OfType<PlaceFile>().Select(step => step.Path)];
        return [.. _groups.Select(group => group with { Steps = [.. group.Steps.Where(step => step is not MoveAside || !placed.Contains(step.Path))] }).Where(group => group.Steps.Count > 0)];
    }
}
