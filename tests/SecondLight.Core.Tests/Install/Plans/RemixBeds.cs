using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>RTX Remix games on a plan bed.</summary>
internal static class RemixBeds
{
    /// <summary>A Direct3D 9 game with its Remix runtime in <paramref name="trex"/>, carrying <paramref name="marker"/> (none: NVIDIA's own), and <paramref name="files"/>.</summary>
    public static PlanBed Game(string trex, string? marker, params TreeFile[] files) =>
        new PlanBed([TreeFile.Bytes(trex + "/" + KnownFiles.D3d9, Runtime(marker)), .. files]).Drawing(GraphicsApi.DX9);

    /// <summary>The mod's <c>rtx.conf</c> at <paramref name="path"/>, in CRLF without a final newline.</summary>
    public static TreeFile Conf(string path) => GameFolders.RtxConfAt(path, RtxConf.Crlf);

    /// <summary>"Swap the Remix runtime" on.</summary>
    public static PlanBed WithRuntimeSwap(this PlanBed bed)
    {
        bed.Settings = RouteSettings.Default with { SwapRemixRuntime = true };
        return bed;
    }

    /// <summary>A Remix runtime <c>d3d9.dll</c> naming <paramref name="marker"/>, its fork's option prefix; none for NVIDIA's own.</summary>
    public static byte[] Runtime(string? marker) => GameFolders.Dll(marker is null ? "NVIDIA's runtime" : "a runtime " + marker);
}
