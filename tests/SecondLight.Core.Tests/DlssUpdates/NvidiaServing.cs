using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Graphics;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.Net;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>NVIDIA's raw runtimes as a fake server serves them: the files, their addresses at a tag, and the requests they got.</summary>
internal static class NvidiaServing
{
    /// <summary>NVIDIA's published runtime stamped <paramref name="version"/> (four parts): just large enough to be one.</summary>
    public static byte[] Runtime(string version, ushort machine = TestPe.Amd64) =>
        new TestPe(machine) { Size = NvidiaFiles.MinRawSize }.WithVersion(new VersionBlock(version)).ToBytes();

    /// <summary>The three runtimes at <paramref name="tag"/>, stamped with these versions (four parts), each handed to <paramref name="serve"/> by its address.</summary>
    public static void Runtimes(string tag, string dlss, string dlssg, string dlssd, Action<string, byte[]> serve)
    {
        serve(GatherFiles.NvidiaRaw(KnownFiles.Dlss, tag), Runtime(dlss));
        serve(GatherFiles.NvidiaRaw(KnownFiles.FrameGeneration, tag), Runtime(dlssg));
        serve(GatherFiles.NvidiaRaw(KnownFiles.RayReconstruction, tag), Runtime(dlssd));
    }

    /// <summary>The requests NVIDIA's three runtimes at <paramref name="tag"/> received.</summary>
    public static int RawRequests(this FakeServer server, string tag) => KnownFiles.NgxRuntimes.Sum(file => server.RequestsTo(GatherFiles.NvidiaRaw(file, tag)));
}
