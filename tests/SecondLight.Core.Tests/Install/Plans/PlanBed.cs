using System.Text;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// A game folder (<c>Game.exe</c> plus what the test adds), Windows' own folder, and the files a gather would have put in
/// the cache: the plan of a route over the folder as surveyed, its preview, its install.
/// </summary>
internal sealed class PlanBed : IDisposable
{
    private readonly GameTree _system = new("System32");
    // Written on first use: a bed installing what a gather bed gathered (every crash point of a replay) never reads it.
    private CachedComponents? _cache;

    /// <param name="files">What the game folder holds besides <c>Game.exe</c>.</param>
    public PlanBed(params IEnumerable<TreeFile> files)
        : this(new RefusalBed([TreeFile.Bytes("Game.exe", GameFolders.Dll("the game")), .. files]))
    {
    }

    private PlanBed(RefusalBed refusal) => Refusal = refusal;

    public RefusalBed Refusal { get; }

    /// <summary>Windows' own folder, whose <c>d3dcompiler_47.dll</c> the survey reads.</summary>
    public string SystemFolder => _system.Root;

    public TransactionBed Bed => Refusal.Bed;

    public GameTree Tree => Bed.Tree;

    /// <summary>The game as the routes read it; its runtimes are read from the folder when the plan is made.</summary>
    public RouteFacts Facts { get; set; } = RouteFactsBeds.Game(executable: "Game.exe");

    public RouteSettings Settings { get; set; } = RouteSettings.Default;

    /// <summary>The install folders, full, of the person's other installs the survey may read ReShade settings from.</summary>
    public IReadOnlyList<string> OtherInstalls { get; set; } = [];

    /// <summary>Where the tool keeps the person's own frame generation files, as the first phase's check is told; none when null.</summary>
    public string? OwnFrameGenerationStore { get; set; }

    /// <summary>The game's route dropdown the check reads; null for one offering the plan's route alone, usable.</summary>
    public RouteChoice? Offer { get; set; }

    /// <summary>What the gather put in the cache: every component's files, version <c>1.0</c>.</summary>
    public GatheredFiles Files => (_cache ??= new()).Files;

    /// <summary>The gather unpacked <paramref name="package"/> as the OptiScaler package, in place of the usual one.</summary>
    public PlanBed WithOptiScaler(params (string Path, byte[] Data)[] package)
    {
        _cache?.Dispose();
        _cache = new(package);
        return this;
    }

    /// <summary>The folder as the last plan surveyed it.</summary>
    public FolderSurvey? Survey { get; private set; }

    /// <summary>A gather whose releases did not hold <paramref name="lacking"/>.</summary>
    public PlanBed Lacking(params IEnumerable<(string Id, string File)> lacking)
    {
        _cache?.Dispose();
        _cache = new(lacking: lacking);
        return this;
    }

    /// <summary>Windows' own <c>d3dcompiler_47.dll</c>, stamped with <paramref name="version"/>.</summary>
    public PlanBed WindowsCompiler(string version)
    {
        File.WriteAllBytes(Path.Join(_system.Root, KnownFiles.Compiler), PlanRuns.Compiler(version));
        return this;
    }

    /// <summary>The plan of <paramref name="route"/> over the folder as it is now, placing <paramref name="files"/> (the gathered ones by default).</summary>
    public async Task<InstallPlan> PlanAsync(CancellationToken cancellationToken, PlanFiles? files = null, RouteId route = RouteId.Native)
    {
        Survey = await SurveyAsync(route, cancellationToken);
        return RoutePlans.For(Request(route), Survey, files ?? Files);
    }

    // The record, the game's runtimes as the reader finds them with it (whether its own nvngx_dlss.dll is beside the
    // executable among them), and the folder as the survey of route's install reads it.
    private async Task<FolderSurvey> SurveyAsync(RouteId route, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await Bed.Records().FindAsync(Tree.PathOf(Bed.InstallFolder), cancellationToken);
        Facts = await PlanRuns.WithRuntimesAsync(Facts, Tree, Bed.InstallFolder, recorded, cancellationToken);
        return await FolderSurvey.ReadAsync(InstallRequest(route).Survey(recorded, _system.Root), cancellationToken);
    }

    /// <summary>The game read with an NVIDIA card beside the processor's graphics: the plan sets the graphics preference.</summary>
    public PlanBed WithTwoCards()
    {
        Facts = RouteFactsBeds.Game(executable: "Game.exe") with { Gpu = RouteFactsBeds.TwoCards };
        return this;
    }

    /// <summary>
    /// A bed holding a copy of this one's game folder and data folder, with its game, settings and the places it reads, its
    /// registries empty and its layer folder under the copy's data folder: one install, many runs. Windows' own folder starts
    /// empty. A bed whose registries hold a registration cannot be cloned (its record and its values name this bed's files by
    /// full path): build it anew instead.
    /// </summary>
    /// <exception cref="InvalidOperationException">The bed's registries hold a value.</exception>
    public PlanBed Clone()
    {
        PlanBed clone = new(Refusal.Clone())
        {
            Facts = Facts,
            Settings = Settings,
            OtherInstalls = OtherInstalls,
            OwnFrameGenerationStore = OwnFrameGenerationStore,
            Offer = Offer,
        };
        clone.Bed.Shared = SharedCopies.Copy(Bed.Shared, Bed.DataRoot, clone.Bed.DataRoot);
        return clone;
    }

    /// <summary>What <paramref name="route"/>'s plan is built for, from <see cref="InstallRequest"/>.</summary>
    public PlanRequest Request(RouteId route = RouteId.Native) => InstallRequest(route).Plan();

    /// <summary>
    /// The request to install <paramref name="route"/>, which the survey's, the plan's and the checks' requests are built from:
    /// the library's game agreeing with <paramref name="facts"/> (the bed's by default), the bed's settings and other installs,
    /// the route offered alone and usable unless the bed offers others.
    /// </summary>
    public RouteInstallRequest InstallRequest(RouteId route, RouteFacts? facts = null)
    {
        RouteFacts read = facts ?? Facts;
        return new()
        {
            Game = Refusal.Game with { Api = read.Api, Bitness = read.Bitness, InstallFolder = Bed.InstallFolder is "" ? null : Tree.PathOf(Bed.InstallFolder) },
            Offer = Offer ?? RefusalGames.Offer(route),
            Route = route,
            Facts = read,
            Settings = Settings,
            OtherInstallFolders = OtherInstalls,
            ToolVersion = "1.0.0-test",
            OwnFrameGenerationStore = OwnFrameGenerationStore,
        };
    }

    public void Dispose()
    {
        Refusal.Dispose();
        _system.Dispose();
        _cache?.Dispose();
    }
}

/// <summary>What a test reads out of a plan.</summary>
internal static class PlanReads
{
    /// <summary>Every step, one per line, as <c>group: what path</c>.</summary>
    public static string Lines(this InstallPlan plan) =>
        string.Join("\n", plan.Groups.SelectMany(group => group.Steps.Select(step => $"{group.Name}: {Line(step)}")));

    /// <summary>The steps of the group named <paramref name="name"/>, joined by <c>, </c>; empty when the plan has no such group.</summary>
    public static string Group(this InstallPlan plan, string name) =>
        string.Join(", ", plan.Groups.Where(group => group.Name == name).SelectMany(group => group.Steps).Select(Line));

    /// <summary>The paths of the group named <paramref name="name"/>' steps, sorted by ordinal, joined by <c>, </c>: for a group whose order is the package's.</summary>
    public static string SortedPaths(this InstallPlan plan, string name) =>
        string.Join(", ", plan.Groups.Where(group => group.Name == name).SelectMany(group => group.Steps).Select(step => step.Path).Order(StringComparer.Ordinal));

    /// <summary>The components the plan places by pattern.</summary>
    public static string[] PatternComponents(this InstallPlan plan) => [.. plan.Groups.SelectMany(group => group.Steps).OfType<PlacePattern>().Select(pattern => pattern.Component)];

    /// <summary>The header's notes, joined by <c> | </c>.</summary>
    public static string Notes(this InstallPlan plan) => string.Join(" | ", plan.Header.Notes);

    /// <summary>Every path more than one step names, joined by <c>, </c>; empty when each is named once.</summary>
    public static string NamedTwice(this InstallPlan plan) =>
        string.Join(", ", plan.Groups.SelectMany(group => group.Steps).Where(step => step.NamesPath).GroupBy(step => step.Path, StringComparer.OrdinalIgnoreCase).Where(named => named.Count() > 1).Select(named => named.Key));

    /// <summary>The header's warnings, joined by <c> | </c>.</summary>
    public static string Warnings(this InstallPlan plan) => string.Join(" | ", plan.Header.Warnings);

    /// <summary>The groups' names, in order, one per line.</summary>
    public static string GroupNames(this InstallPlan plan) => string.Join("\n", plan.Groups.Select(group => group.Name));

    /// <summary>The manifest the Vulkan layer step writes.</summary>
    public static byte[] Manifest(this InstallPlan plan) => plan.Groups.SelectMany(group => group.Steps).OfType<RegisterLayer>().Single().Manifest.ToArray();

    /// <summary>The bytes <paramref name="path"/> is placed from.</summary>
    public static byte[] Placed(this InstallPlan plan, string path) =>
        plan.Groups.SelectMany(group => group.Steps).OfType<PlaceFile>().Single(step => step.Path == path).Source switch
        {
            GeneratedSource generated => generated.Bytes.ToArray(),
            CachedSource cached => File.ReadAllBytes(cached.Path),
            FileSource other => throw new AssertFailedException($"{path} is placed from {other}"),
        };

    /// <summary>The class <paramref name="path"/> is recorded under.</summary>
    public static EntryClass ClassOf(this InstallPlan plan, string path) =>
        plan.Groups.SelectMany(group => group.Steps).OfType<PlaceFile>().Single(step => step.Path == path).Class;

    public static string Text(this InstallPlan plan, string path) => Encoding.UTF8.GetString(plan.Placed(path));

    /// <summary>The one config edit <paramref name="plan"/> makes.</summary>
    public static SetConfigKey Edit(this InstallPlan plan) => plan.Groups.SelectMany(group => group.Steps).OfType<SetConfigKey>().Single();

    private static string Line(PlanStep step) => step switch
    {
        PlaceFile place => $"place {place.Path}",
        MoveAside aside => $"aside {aside.Path} ({aside.Backup})",
        KeepEntry keep => $"keep {keep.Path}",
        RegisterLayer layer => $"layer {layer.Layer}",
        SetGraphicsPreference preference => $"preference {preference.Path}",
        _ => $"{step.GetType().Name} {step.Path}",
    };
}

/// <summary>The files a gather would have put in the cache: every component's, version <c>1.0</c>.</summary>
internal sealed class CachedComponents : IDisposable
{
    private static readonly (string Id, string File)[] _components =
    [
        .. ReShadeInstaller.Files.Select(file => (ComponentIds.ReShade, file)),
        (ComponentIds.Renodx, KnownFiles.RenodxAddon),
        (ComponentIds.Dlssnr, KnownFiles.NeuralRendering),
        (ComponentIds.Dlss, KnownFiles.Dlss),
        (ComponentIds.Dlssd, KnownFiles.RayReconstruction),
        (ComponentIds.Upstream, ReleaseComponents.UpstreamAsset),
        (ComponentIds.Bridge, KnownFiles.BridgeAddon),
        (ComponentIds.RenodxSf, KnownFiles.ShortFuseAddon),
        (ComponentIds.Reframework, KnownFiles.Dinput8),
        .. ReleaseComponents.DxvkLayout.Select(file => (ComponentIds.Dxvk, file.Path)),
        .. FeederRelease.LooseNames.Select(file => (ComponentIds.Feeder, file)),
        .. BranchSnapshots.Headers.Select(file => (ComponentIds.ShaderHeaders, file)),
        (ComponentIds.Lumenite, BranchSnapshots.LumeniteKernel),
        .. BranchSnapshots.LumeniteIncludes.Select(file => (ComponentIds.Lumenite, file)),
        (ComponentIds.Lumenite, BranchSnapshots.LumeniteTexture),
        (ComponentIds.Vort, BranchSnapshots.VortMotion),
        (ComponentIds.Vort, BranchSnapshots.VortTexture),
        .. StandaloneComponent.StandaloneFiles.Select(file => (ComponentIds.Standalone, file)),
        (ComponentIds.Standalone, StandaloneComponent.StandaloneBoundary),
        (ComponentIds.Dlssg, KnownFiles.FrameGeneration),
        .. RouteAddOns.Of(RouteId.Uplift).Concat([ListedComponents.UpliftShader, ListedComponents.UpliftMaskShader]).Select(file => (ComponentIds.Uplift, file)),
        .. PlanNames.OwnFrameGenerationNames.Select(file => (ComponentIds.OwnFrameGeneration, file)),

        // remix's runtime swap, and RTX 40 multi-frame generation's unlock and loader.
        (ComponentIds.RemixRuntime, KnownFiles.D3d9),
        (ComponentIds.RemixRuntime, KnownFiles.RemixNgx),
        .. ListedComponents.MfgFiles.Select(file => (ComponentIds.Mfg, file)),
        (ComponentIds.AsiLoader, KnownFiles.Dinput8),
    ];

    /// <summary>The settings file OptiScaler's package ships, in the tests' packages.</summary>
    public const string OptiScalerIniText = "; the package's own settings\r\n[DlssNr]\r\nEnabled=false\r\n";

    /// <summary>The OptiScaler package a gather unpacks by default: its DLL and settings, the forwarder, the FSR 3.1 libraries, a licence, and what the route leaves out.</summary>
    public static (string Path, byte[] Data)[] OptiScalerPackage { get; } =
    [
        (KnownFiles.OptiScalerDll, GameFolders.Dll("OptiScaler")),
        (KnownFiles.OptiScalerIni, Encoding.UTF8.GetBytes(OptiScalerIniText)),
        (KnownFiles.OptiScalerForwarder, GameFolders.Dll("forwarder")),
        .. OptiScalerIni.FrameGenerationLibraries.Select(library => (library, GameFolders.Dll(library))),
        ("Licenses/LICENSE.txt", Encoding.UTF8.GetBytes("GPL-3.0")),
        ("OptiScaler.pdb", Encoding.UTF8.GetBytes("symbols")),
        ("setup_windows.bat", Encoding.UTF8.GetBytes("@echo off")),
    ];

    /// <summary>VORT's includes, which only its download names: the pattern's files, as the archive holds them.</summary>
    public static readonly string[] VortIncludes = ["vort_Common.fxh", "vort_Motion_UI.fxh"];

    /// <summary>VORT's archive's members below the commit's folder: its motion shader, its includes, its texture.</summary>
    public static readonly string[] VortMembers =
        [BranchSnapshots.VortMotion, .. VortIncludes.Select(include => BranchSnapshots.VortIncludes + "/" + include), BranchSnapshots.VortTexture];

    private readonly GameTree _cache = new("cache");

    /// <param name="optiScaler">The OptiScaler package the gather unpacked: <see cref="OptiScalerPackage"/> when null.</param>
    /// <param name="lacking">The files the releases did not hold, left out; none when null.</param>
    public CachedComponents(IEnumerable<(string Path, byte[] Data)>? optiScaler = null, IEnumerable<(string Id, string File)>? lacking = null)
    {
        string package = Path.Join(_cache.Root, ComponentIds.OptiScaler);
        foreach ((string path, byte[] data) in optiScaler ?? OptiScalerPackage)
        {
            string full = Path.Join(package, path);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, data);
            if (path == KnownFiles.OptiScalerIni)
            {
                Files.Add(ComponentIds.OptiScaler, path, full, FileFacts.Of(data), data);
            }
        }

        Files.AddMembers(ComponentIds.OptiScaler, ComponentLayout.Unpacked(package));
        Files.Version(ComponentIds.OptiScaler, "1.0");

        foreach ((string id, string file) in _components.Except(lacking ?? []))
        {
            string path = Path.Join(_cache.Root, id, file);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Bytes(id, file));
            Files.Add(id, file, path, FileFacts.Of(Bytes(id, file)), Bytes(id, file));
            Files.Version(id, "1.0");
        }

        Files.AddMembers(ComponentIds.Vort, VortArchive());
    }

    // VORT's archive as unpacked: its motion shader, its includes, its texture, below the commit's folder.
    private IEnumerable<UnpackedFile> VortArchive()
    {
        foreach (string member in VortMembers)
        {
            string relative = "vort_Shaders-1.0/" + member;
            string path = Path.Join(_cache.Root, "unpacked", relative);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Bytes(ComponentIds.Vort, member));
            yield return new(relative, path);
        }
    }

    public GatheredFiles Files { get; } = new();

    /// <summary>The bytes the gather fetched for <paramref name="file"/> of <paramref name="id"/>.</summary>
    public static byte[] Bytes(string id, string file) =>
        file.EndsWith(".json", StringComparison.Ordinal) ? Encoding.UTF8.GetBytes($$$"""{"layer":{"name":"{{{file}}}"}}""")
        : file.EndsWith(".ini", StringComparison.Ordinal) || file.EndsWith(".fx", StringComparison.Ordinal) ? Encoding.UTF8.GetBytes($"{id} {file}\r\n")
        : id == ComponentIds.RemixRuntime && file == KnownFiles.D3d9 ? GameFolders.Dll($"{id} {file} rtx.neuralRendering") // lunks' runtime names its fork, as the real one does.
        : GameFolders.Dll($"{id} {file}");

    /// <summary>The setup's layer manifest <paramref name="file"/> as the plan rewrites it for the layer folder.</summary>
    public static byte[] LayerManifest(string file) => LayerKind.All.Single(kind => kind.Manifest == file).Rewrite(Bytes(ComponentIds.ReShade, file));

    public void Dispose() => _cache.Dispose();
}

/// <summary>The shader route plans' places the feeder's and the standalone route's tests share, as plan lines.</summary>
internal static class ShaderRouteLines
{
    /// <summary>The folder VORT's includes are placed in.</summary>
    public const string Includes = "reshade-shaders/Shaders/Includes/";

    /// <summary>ReShade's three headers placed.</summary>
    public const string Headers = "place reshade-shaders/Shaders/ReShade.fxh, place reshade-shaders/Shaders/ReShadeUI.fxh, place reshade-shaders/Shaders/DrawText.fxh";

    /// <summary>VORT's motion shader, its includes' pattern and its texture placed.</summary>
    public const string Vort = "place reshade-shaders/Shaders/vort_Motion.fx, PlacePattern " + Includes + "*.fxh, place reshade-shaders/Textures/vort_BlueNoise.png";
}

/// <summary>A plan bed's previous install as a test sets it, for a route the bed cannot install.</summary>
internal static class PlanBedRecords
{
    /// <summary>The settings <paramref name="plan"/>'s record keeps, as its replay holds them.</summary>
    public static RouteSettings Choices(this InstallPlan plan) => plan.Header.Replay!.Choices;

    /// <summary>
    /// The plan of <paramref name="route"/> over the folder as it is, as if the previous install had been route
    /// <paramref name="previous"/> placing <paramref name="component"/> with <paramref name="choices"/>.
    /// </summary>
    public static async Task<InstallPlan> PlanAfterAsync(this PlanBed bed, RouteId route, RouteId previous, string component, RouteSettings choices, CancellationToken cancellationToken)
    {
        _ = await bed.PlanAsync(cancellationToken, route: route);
        FolderSurvey after = bed.Survey! with { PreviousReplay = Recorded.Replay(previous, choices), PreviousComponents = new Dictionary<string, string> { [component] = "1.0" } };
        return RoutePlans.For(bed.Request(route), after, bed.Files);
    }
}

/// <summary>What a test does with a plan bed besides planning.</summary>
internal static class PlanRuns
{
    /// <summary>
    /// <paramref name="facts"/> with the game's runtimes as the reader finds them in <paramref name="tree"/> with the record, and
    /// which of its own sit beside the executable.
    /// </summary>
    public static async Task<RouteFacts> WithRuntimesAsync(RouteFacts facts, GameTree tree, string installFolder, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        GameRuntimes runtimes = await GameRuntimesReader.ReadAsync(tree.PathOf("Game.exe"), tree.Root, null, recorded, cancellationToken);
        return facts with { Runtimes = runtimes, OwnBesideExecutable = RouteFacts.OwnIn(runtimes.DlssEvidence, RecordPaths.Key(installFolder)) };
    }

    /// <summary>A <c>d3dcompiler_47.dll</c> stamped with <paramref name="version"/>.</summary>
    public static byte[] Compiler(string version) => new TestPe().WithVersion(new VersionBlock(version)).ToBytes();

    /// <summary>The plan's install, as the transaction runs it.</summary>
    public static Task<InstallOutcome> InstallAsync(this PlanBed bed, CancellationToken cancellationToken) => bed.InstallAsync(RouteId.Native, cancellationToken);

    /// <summary>The install of <paramref name="route"/>'s plan, its patterns expanded over the bed's cached files, as the transaction runs it.</summary>
    public static Task<InstallOutcome> InstallAsync(this PlanBed bed, RouteId route, CancellationToken cancellationToken) => bed.InstallAsync(route, bed.Files, cancellationToken);

    /// <summary>The install of <paramref name="route"/>'s plan over <paramref name="files"/>, its patterns expanded over them, as the transaction runs it.</summary>
    public static async Task<InstallOutcome> InstallAsync(this PlanBed bed, RouteId route, GatheredFiles files, CancellationToken cancellationToken) =>
        await bed.Bed.InstallAsync(await bed.GatheredPlanAsync(route, cancellationToken, files), cancellationToken);

    /// <summary><paramref name="route"/>'s plan over <paramref name="files"/> (the bed's cached files by default), its patterns expanded, as after the gather.</summary>
    public static async Task<InstallPlan> GatheredPlanAsync(this PlanBed bed, RouteId route, CancellationToken cancellationToken, GatheredFiles? files = null)
    {
        files ??= bed.Files;
        return await PatternExpansion.ExpandAsync(await bed.PlanAsync(cancellationToken, files, route), files, cancellationToken);
    }

    /// <summary>The first phase's check of <paramref name="plan"/>, the survey passed so a taken proxy name is refused.</summary>
    public static Task<InstallCheck> CheckAsync(this PlanBed bed, InstallPlan plan, CancellationToken cancellationToken) =>
        bed.Refusal.CheckAsync(bed.RefusalRequest(plan), cancellationToken);

    /// <summary>The checks' request for <paramref name="plan"/>: the bed's game, offer, settings and survey, and where the tool keeps the person's own frame generation files.</summary>
    public static RefusalRequest RefusalRequest(this PlanBed bed, InstallPlan plan) =>
        bed.InstallRequest(plan.Header.Replay!.Route).Refusal(plan, bed.Survey ?? throw new InvalidOperationException("the bed has not planned yet"), null);

    /// <summary>The first phase's blockers over the plan of the folder as it is, as <c>kind: text</c> lines; empty when none.</summary>
    public static async Task<string> RefusedAsync(this PlanBed bed, CancellationToken cancellationToken) =>
        await bed.RefusedAsync(await bed.PlanAsync(cancellationToken), cancellationToken);

    /// <summary>The first phase's blockers over <paramref name="plan"/>, as <c>kind: text</c> lines; empty when none.</summary>
    public static async Task<string> RefusedAsync(this PlanBed bed, InstallPlan plan, CancellationToken cancellationToken) =>
        (await bed.CheckAsync(plan, cancellationToken)).Lines();

    /// <summary>What the preview of <paramref name="plan"/> lists: the files written, then those backed up.</summary>
    public static async Task<string> PreviewedAsync(this PlanBed bed, InstallPlan plan, CancellationToken cancellationToken)
    {
        var preview = InstallPreview.Of(await bed.CheckAsync(plan, cancellationToken));
        return string.Join(", ", preview.Written.Select(file => file.Path)) + " | " + string.Join(", ", preview.BackedUp);
    }
}

/// <summary>What a test runs on a plan bed to check the folder: writes over it, and runs that must leave it as it was.</summary>
internal static class PlanBedChecks
{
    /// <summary>Writes <paramref name="bytes"/> over the file at <paramref name="path"/>, as a mod's update or the person would.</summary>
    public static Task WriteAsync(this PlanBed bed, string path, byte[] bytes, CancellationToken cancellationToken) => File.WriteAllBytesAsync(bed.Tree.PathOf(path), bytes, cancellationToken);

    /// <summary>
    /// Installs <paramref name="route"/> with the bed's settings, then uninstalls to the end, and fails the test unless the folder
    /// is as it was, <paramref name="rewritten"/> byte for byte with a new modified time.
    /// </summary>
    public static async Task AssertUninstallRestoresAsync(this PlanBed bed, RouteId route, CancellationToken cancellationToken, params string[] rewritten)
    {
        TreeSnapshot before = bed.Bed.Snapshot();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(route, cancellationToken));
        await bed.AssertUninstallLeavesAsync(before, cancellationToken, rewritten);
    }

    /// <summary>
    /// Uninstalls to the end, then fails the test unless the folder is as it was at <paramref name="before"/>,
    /// <paramref name="rewritten"/> byte for byte with a new modified time.
    /// </summary>
    public static async Task AssertUninstallLeavesAsync(this PlanBed bed, TreeSnapshot before, CancellationToken cancellationToken, params string[] rewritten)
    {
        _ = await bed.Bed.UninstallFinishedAsync(cancellationToken);
        before.AssertSame(bed.Bed.Snapshot(), rewritten);
    }

    /// <summary>The check after the gather over <paramref name="plan"/>, as the bed's gathered files.</summary>
    public static Task<InstallCheck> CheckGatheredAsync(this PlanBed bed, InstallPlan plan, CancellationToken cancellationToken) =>
        bed.Refusal.CheckGatheredAsync(bed.RefusalRequest(plan), bed.Files, cancellationToken);

    /// <summary>The first phase's blockers over <paramref name="route"/>'s plan, failing the test if the check changed the folder.</summary>
    public static async Task<string> RefusedWritingNothingAsync(this PlanBed bed, RouteId route, CancellationToken cancellationToken)
    {
        TreeSnapshot before = bed.Bed.Snapshot();
        string refused = await bed.RefusedAsync(await bed.PlanAsync(cancellationToken, route: route), cancellationToken);
        before.AssertSame(bed.Bed.Snapshot());
        return refused;
    }
}

/// <summary>The game a test sets on a plan bed, and the places outside the game folder it can give a plan.</summary>
internal static class PlanBedGames
{
    /// <summary>The game draws with <paramref name="api"/>, is <paramref name="bitness"/>, and runs <paramref name="executable"/>; the rest stays.</summary>
    public static PlanBed Drawing(this PlanBed bed, GraphicsApi api, Bitness bitness = Bitness.Bits64, string executable = "Game.exe")
    {
        bed.Facts = bed.Facts with { Api = api, Bitness = bitness, ExecutableName = executable };
        return bed;
    }

    /// <summary>The DXVK box ticked.</summary>
    public static PlanBed ThroughDxvk(this PlanBed bed)
    {
        bed.Settings = bed.Settings with { Dxvk = true };
        return bed;
    }

    /// <summary>A Capcom RE Engine game.</summary>
    public static PlanBed ReEngine(this PlanBed bed)
    {
        bed.Facts = bed.Facts with { IsReEngine = true };
        return bed;
    }

    /// <summary>Gives the bed empty registries and the layer folder in its data folder, so a plan may register a layer.</summary>
    public static void WithLayerFolder(this PlanBed bed) =>
        bed.Bed.Shared = new SharedPlaces(new FakeUserRegistry(), new Library.Stores.FakeRegistry(), Path.Join(bed.Bed.DataRoot, "reshade-vulkan"));
}

/// <summary>What a test reads of a plan bed's folder, and asks of a plan once gathered.</summary>
internal static class PlanBedFolder
{
    /// <summary>What the native route adds to an empty folder, as <see cref="AddedSince"/> lists it.</summary>
    public const string NativeFiles = "dxgi.dll, nvngx_dlss.dll, nvngx_dlssnr.dll, renodx-dlss5.addon64, ReShade.ini, second-light.json";

    /// <summary>The files the folder holds that it did not hold at <paramref name="before"/>, logs aside, as the snapshot sorts them.</summary>
    public static string AddedSince(this PlanBed bed, TreeSnapshot before) =>
        string.Join(", ", before.Change(bed.Bed.Snapshot()).Added.Where(path => !path.EndsWith(".log", StringComparison.Ordinal)));

    /// <summary>
    /// Installs <paramref name="route"/>, reads the folder with <paramref name="whileIn"/>, uninstalls, and asserts the folder is
    /// byte for byte as it was before.
    /// </summary>
    /// <returns>What <paramref name="whileIn"/> read.</returns>
    public static async Task<T> RoundTripAsync<T>(this PlanBed bed, RouteId route, Func<PlanBed, T> whileIn, CancellationToken cancellationToken)
    {
        TreeSnapshot before = bed.Bed.Snapshot();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(route, cancellationToken));
        T seen = whileIn(bed);
        await bed.AssertUninstallLeavesAsync(before, cancellationToken);
        return seen;
    }

    /// <summary>The blockers of the check after the gather of <paramref name="plan"/> over the bed's files, as <c>kind: text</c> lines; empty when none.</summary>
    public static async Task<string> GatheredRefusedAsync(this PlanBed bed, InstallPlan plan, CancellationToken cancellationToken) =>
        (await bed.CheckGatheredAsync(plan, cancellationToken)).Lines();
}
