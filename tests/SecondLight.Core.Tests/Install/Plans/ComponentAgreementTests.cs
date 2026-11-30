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
    private static readonly RouteId[] _written = [RouteId.Native, RouteId.Upstream, RouteId.Bridge, RouteId.Renodx];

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
    public async Task Every_component_gathered_is_placed_and_nothing_else(string shape)
    {
        foreach (RouteId route in _written)
        {
            (string gathered, string placed) = await ComponentsAsync(shape, route);

            Assert.AreEqual(gathered, placed, $"{route.Id()}, {shape}");
        }
    }

    // The components the gather fetches and those the plan places, each sorted and joined.
    private async Task<(string Gathered, string Placed)> ComponentsAsync(string shape, RouteId route)
    {
        using PlanBed bed = Shaped(shape);
        RecordingFiles files = new(bed.Files);
        _ = await bed.PlanAsync(Ct, files, route);
        return (Joined(RouteComponents.For(route, bed.Facts, bed.Settings)), Joined(files.Asked));
    }

    private static string Joined(IEnumerable<string> ids) => string.Join(", ", ids.Order(StringComparer.Ordinal));

    private static PlanBed Shaped(string shape) => shape switch
    {
        "Direct3D 12" => new PlanBed(),
        "Direct3D 11" => new PlanBed().Drawing(GraphicsApi.DX11),
        "Direct3D 11, the DXVK box ticked" => new PlanBed().Drawing(GraphicsApi.DX11).ThroughDxvk(),
        "Direct3D 11, a game known to need DXVK" => new PlanBed().Drawing(GraphicsApi.DX11, executable: "mgsvtpp.exe"),
        "Direct3D 9" => new PlanBed().Drawing(GraphicsApi.DX9),
        "Direct3D 9, Source engine" => new PlanBed(TreeFile.Bytes("bin/win64/shaderapidx9.dll", new TestPe().ToBytes())).Drawing(GraphicsApi.DX9),
        "Direct3D 8" => new PlanBed().Drawing(GraphicsApi.DX8, Bitness.Bits32),
        "Vulkan" => new PlanBed().Drawing(GraphicsApi.Vulkan),
        "OpenGL" => new PlanBed().Drawing(GraphicsApi.OpenGL),
        "RE Engine" => new PlanBed().ReEngine(),
        "its own DLSS beside, kept" => new PlanBed(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = true } },
        "its own DLSS beside, swapped" => new PlanBed(PlanFolders.GameDlss) { Settings = RouteSettings.Default with { KeepGameDlss = false } },
        "its own DLSS in a plugin folder" => new PlanBed(TreeFile.Bytes("Engine/Plugins/DLSS/nvngx_dlss.dll", GameFolders.Dll("the game's dlss"))) { Settings = RouteSettings.Default with { KeepGameDlss = false } },
        "ray reconstruction swapped" => new PlanBed(TreeFile.Bytes("nvngx_dlssd.dll", GameFolders.Dll("the game's dlssd"))) { Settings = RouteSettings.Default with { RayReconstructionLabel = "1.0" } },
        "ray reconstruction asked for and not shipped" => new PlanBed { Settings = RouteSettings.Default with { RayReconstructionLabel = "1.0" } },
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "no such game"),
    };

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

        public override string? Failure(string id) => gathered.Failure(id);
    }
}
