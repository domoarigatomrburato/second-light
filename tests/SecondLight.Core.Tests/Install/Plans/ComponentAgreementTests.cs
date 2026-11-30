using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// The plan and the gather agree on the components: every component the gather fetches for a route, a game and the settings
/// (<see cref="RouteComponents.For"/>, the list the gather walks) is placed by the plan, and the plan places nothing else.
/// </summary>
[TestClass]
public sealed class ComponentAgreementTests(TestContext testContext)
{
    private static readonly RouteId[] _written = [RouteId.Native, RouteId.Upstream, RouteId.Bridge, RouteId.Renodx, RouteId.Feeder, RouteId.Standalone, RouteId.OptiScaler, RouteId.Uplift];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow("Direct3D 12")]
    [DataRow("Direct3D 11")]
    [DataRow("Direct3D 11, the DXVK box ticked")]
    [DataRow("Direct3D 11, a game known to need DXVK")]
    [DataRow("Direct3D 9")]
    [DataRow("Direct3D 9, Source engine")]
    [DataRow("Direct3D 8")]
    [DataRow("Vulkan")]
    [DataRow("OpenGL")]
    [DataRow("RE Engine")]
    [DataRow("its own DLSS beside, kept")]
    [DataRow("its own DLSS beside, swapped")]
    [DataRow("its own DLSS in a plugin folder")]
    [DataRow("ray reconstruction swapped")]
    [DataRow("ray reconstruction asked for and not shipped")]
    [DataRow("32-bit, Direct3D 11")]
    [DataRow("the helper process, its own DLSS beside, kept")]
    [DataRow("its own frame generation beside, kept")]
    [DataRow("its own frame generation beside, swapped")]
    [DataRow("VORT chosen")]
    [DataRow("the feeder's own motion vectors chosen")]
    [DataRow("FSR, no DLSS")]
    [DataRow("own frame generation files")]
    [DataRow("RTX 40 multi-frame generation")]
    [DataRow("RTX 40 multi-frame generation, RE Engine")]
    public async Task Every_component_gathered_is_placed_and_nothing_else(string shape)
    {
        foreach (RouteId route in _written)
        {
            (string gathered, string placed) = await ComponentsAsync(shape, route);

            Assert.AreEqual(gathered, placed, $"{route.Id()}, {shape}");
        }
    }

    [TestMethod]
    [DataRow("a Remix runtime with the pass")]
    [DataRow("a Remix runtime with the pass below bin")]
    [DataRow("NVIDIA's Remix runtime, swapped")]
    public async Task Remix_places_every_component_gathered_and_nothing_else(string shape)
    {
        (string gathered, string placed) = await ComponentsAsync(shape, RouteId.Remix);

        Assert.AreEqual(gathered, placed, shape);
    }

    // The components the gather fetches and those the plan places, each sorted and joined.
    private async Task<(string Gathered, string Placed)> ComponentsAsync(string shape, RouteId route)
    {
        using PlanBed bed = AgreementShapes.Of(shape);
        RecordingFiles files = new(bed.Files);
        string[] patterns = (await bed.PlanAsync(Ct, files, route)).PatternComponents();
        return (Joined(RouteComponents.For(route, bed.Facts, bed.Settings)), Joined(files.Asked.Union(patterns)));
    }

    private static string Joined(IEnumerable<string> ids) => string.Join(", ", ids.Order(StringComparer.Ordinal));

    /// <summary>The gathered files, with every component the plan asks for a file of.</summary>
    private sealed class RecordingFiles(PlanFiles gathered) : PlanFiles
    {
        public HashSet<string> Asked { get; } = [with(StringComparer.Ordinal)];

        public override PlacedBytes Of(string id, string file)
        {
            _ = Asked.Add(id);
            return gathered.Of(id, file);
        }

        public override ReadOnlyMemory<byte> Content(string id, string file)
        {
            _ = Asked.Add(id);
            return gathered.Content(id, file);
        }

        public override bool? Holds(string id, string path) => gathered.Holds(id, path);

        public override string? Failure(string id) => gathered.Failure(id);
    }
}

/// <summary>The games the agreement is checked over, each a plan bed made fresh.</summary>
internal static class AgreementShapes
{
    private static readonly Dictionary<string, Func<PlanBed>> _shapes = new(StringComparer.Ordinal)
    {
        ["Direct3D 12"] = () => new PlanBed(),
        ["Direct3D 11"] = () => new PlanBed().Drawing(GraphicsApi.DX11),
        ["Direct3D 11, the DXVK box ticked"] = () => new PlanBed().Drawing(GraphicsApi.DX11).ThroughDxvk(),
        ["Direct3D 11, a game known to need DXVK"] = () => new PlanBed().Drawing(GraphicsApi.DX11, executable: "mgsvtpp.exe"),
        ["Direct3D 9"] = () => new PlanBed().Drawing(GraphicsApi.DX9),
        ["Direct3D 9, Source engine"] = () => new PlanBed(TreeFile.Bytes("bin/win64/shaderapidx9.dll", new TestPe().ToBytes())).Drawing(GraphicsApi.DX9),
        ["Direct3D 8"] = () => new PlanBed().Drawing(GraphicsApi.DX8, Bitness.Bits32),
        ["Vulkan"] = () => new PlanBed().Drawing(GraphicsApi.Vulkan),
        ["OpenGL"] = () => new PlanBed().Drawing(GraphicsApi.OpenGL),
        ["RE Engine"] = () => new PlanBed().ReEngine(),
        ["its own DLSS beside, kept"] = () => new PlanBed(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = true } },
        ["its own DLSS beside, swapped"] = () => new PlanBed(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = false } },
        ["its own DLSS in a plugin folder"] = () => new PlanBed(TreeFile.Bytes("Engine/Plugins/DLSS/nvngx_dlss.dll", GameFolders.Dll("the game's dlss"))) { Settings = RouteSettings.Default with { KeepGameDlss = false } },
        ["ray reconstruction swapped"] = () => new PlanBed(TreeFile.Bytes("nvngx_dlssd.dll", GameFolders.Dll("the game's dlssd"))) { Settings = RouteSettings.Default with { RayReconstructionLabel = "1.0" } },
        ["ray reconstruction asked for and not shipped"] = () => new PlanBed { Settings = RouteSettings.Default with { RayReconstructionLabel = "1.0" } },
        ["32-bit, Direct3D 11"] = () => new PlanBed().Drawing(GraphicsApi.DX11, Bitness.Bits32),
        ["the helper process, its own DLSS beside, kept"] = () => new PlanBed(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = true, HelperProcess = true } },
        ["its own frame generation beside, kept"] = () => new PlanBed(PlanFolders.GameDlssg) { Settings = RouteSettings.Default with { KeepGameDlss = true } },
        ["its own frame generation beside, swapped"] = () => new PlanBed(PlanFolders.GameDlssg) { Settings = RouteSettings.Default with { KeepGameDlss = false } },
        ["VORT chosen"] = () => new PlanBed { Settings = RouteSettings.Default with { MotionProvider = MotionProvider.Vort } },
        ["the feeder's own motion vectors chosen"] = () => new PlanBed { Settings = RouteSettings.Default with { MotionProvider = MotionProvider.BuiltIn } },
        ["FSR, no DLSS"] = () => new PlanBed(TreeFile.Bytes("ffx_fsr2_api_x64.dll", GameFolders.Dll("the game's FSR"))),
        ["own frame generation files"] = () => new PlanBed { Settings = RouteSettings.Default with { OwnFrameGeneration = OwnFrameGeneration.Sm86Winmm } },
        ["RTX 40 multi-frame generation"] = () => MfgBeds.Game([KnownFiles.Dinput8]),
        ["RTX 40 multi-frame generation, RE Engine"] = () => MfgBeds.Game([KnownFiles.Dinput8, KnownFiles.Winmm]).ReEngine(),
        ["a Remix runtime with the pass"] = () => RemixBeds.Game(".trex", "rtx.neuralRendering"),
        ["a Remix runtime with the pass below bin"] = () => RemixBeds.Game("bin/.trex", "rtx.neuralUplift", RemixBeds.Conf("rtx.conf")),
        ["NVIDIA's Remix runtime, swapped"] = () => RemixBeds.Game(".trex", null).WithRuntimeSwap(),
    };

    /// <summary>A new bed of the game named <paramref name="shape"/>.</summary>
    public static PlanBed Of(string shape) =>
        _shapes.TryGetValue(shape, out Func<PlanBed>? make) ? make() : throw new ArgumentOutOfRangeException(nameof(shape), shape, "no such game");
}
