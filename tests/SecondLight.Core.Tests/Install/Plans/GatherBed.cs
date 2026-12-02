using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Archives;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.Components.Fetch;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// A gather on the network test bed: reshade.me's setup with its appended zip, the mirror's list and builds (no digests,
/// so only the signer, faked as NVIDIA's, checks their contents), and NVIDIA's own runtimes when the test serves them.
/// </summary>
internal sealed class GatherBed : IDisposable
{
    /// <summary>The tag of the pinned RTX 40 <c>nvngx_dlssnr.dll</c> build, whose pin lists sm 89 and 120.</summary>
    public const string RtxFortyTag = "dlssnr-310.8.0-RTX40";

    /// <summary>The tag of the default OptiScaler build's newest release, as <see cref="GatherBedReleases.OptiScaler"/> serves it.</summary>
    public const string OptiScalerTag = "v0.2.0-dlssnr";

    /// <summary>The setup reshade-home.html links.</summary>
    public const string Setup = "https://reshade.me/downloads/ReShade_Setup_6.8.0_Addon.exe";

    private readonly GameTree _own = new("own");

    // Whether NVIDIA's latest-release redirect has its answer: served, or failing once the first gather starts.
    private bool _nvidiaAnswered;

    /// <param name="context">The test's.</param>
    /// <param name="manifest64">The 64-bit layer manifest ReShade's setup holds; the real one when null.</param>
    public GatherBed(TestContext context, byte[]? manifest64 = null)
    {
        Components = new(context);
        _ = Components.Fixture("https://reshade.me/", "reshade-home.html");
        _ = Components.Server.AnswerBytes(Setup, [.. new TestPe().ToBytes(), .. GatherFiles.Zip(("ReShade64.dll", GatherFiles.Dll("64")), ("ReShade32.dll", GatherFiles.Dll("32")), ("ReShade64.json", manifest64 ?? SharedBeds.SetupManifest(RegisteredLayer.VulkanLayer64)), ("ReShade32.json", SharedBeds.SetupManifest(RegisteredLayer.VulkanLayer32)))]);
        OwnAddon = Path.Join(_own.Root, "renodx-dlss5.addon64");
        File.WriteAllBytes(OwnAddon, GatherFiles.Dll("my renodx"));
    }

    public ComponentsBed Components { get; }

    /// <summary>The person's own <c>renodx-dlss5.addon64</c>, outside the game folder.</summary>
    public string OwnAddon { get; }

    /// <summary>The mirror lists these releases, newest first, each one zip asset holding <paramref name="releases"/>' member; NVIDIA's redirect fails unless served.</summary>
    public GatherBed Mirror(params (string Tag, string Member, byte[] Data)[] releases)
    {
        GatherFiles.ServeMirror(Components, releases);
        return this;
    }

    /// <summary>NVIDIA's own latest release cannot be reached, so the runtimes come from the mirror.</summary>
    public GatherBed NvidiaUnreachable()
    {
        _ = Components.Unreachable(MirrorBed.NvidiaLatest);
        _nvidiaAnswered = true;
        return this;
    }

    /// <summary>NVIDIA's latest release is <c>v310.9.16</c>, its raw <c>nvngx_dlss.dll</c> and <c>nvngx_dlssd.dll</c> served as <paramref name="dll"/>.</summary>
    public GatherBed Nvidia(byte[] dll)
    {
        GatherFiles.ServeNvidia(Components, dll);
        _nvidiaAnswered = true;
        return this;
    }

    /// <summary>
    /// The usual mirror: a dlssnr build for RTX 50, the pinned RTX 40 build (its file is not the pinned one, so it is never
    /// placed), one for RTX 30 and RTX 50, a <c>nvngx_dlss.dll</c> and a <c>nvngx_dlssd.dll</c>.
    /// </summary>
    public GatherBed UsualMirror() => Mirror(UsualRows);

    /// <summary>The usual mirror's releases (<see cref="UsualMirror"/>), newest first.</summary>
    public static (string Tag, string Member, byte[] Data)[] UsualRows =>
    [
        ("dlssnr-310.9.16-nvidia", "nvngx_dlssnr.dll", GatherFiles.Dlssnr(120)),
        (RtxFortyTag, "nvngx_dlssnr.dll", GatherFiles.Dlssnr(89, 120)),
        ("dlssnr-310.8.0", "nvngx_dlssnr.dll", GatherFiles.Dlssnr(86, 120)),
        ("dlss-310.9.16", "nvngx_dlss.dll", GatherFiles.Dll("mirror dlss")),
        ("dlssd-310.9.16", "nvngx_dlssd.dll", GatherFiles.Dll("mirror dlssd")),
    ];

    /// <summary>
    /// Native on <paramref name="facts"/> (an RTX 5070 game shipping ray reconstruction by default), the person's own add-on,
    /// ray reconstruction swapped, <paramref name="settings"/> on top; the person's own frame generation files kept in
    /// <paramref name="ownFrameGenerationStore"/>.
    /// </summary>
    public Task<GatheredFiles> GatherAsync(Func<RouteSettings, RouteSettings>? settings = null, RouteId route = RouteId.Native, RouteFacts? facts = null, string? ownFrameGenerationStore = null)
    {
        RouteSettings chosen = RouteSettings.Default with { RenodxFile = OwnAddon, RayReconstructionLabel = "310.9.16" };
        if (!_nvidiaAnswered)
        {
            _ = NvidiaUnreachable();
        }

        PlanGather gather = new(Components.Run, Components.Files, NullLogger.Instance);
        GatherRequest request = GatherRequests.Of(route, facts ?? GatherFiles.Rtx50Game, (settings ?? (read => read))(chosen)) with { OwnFrameGenerationStore = ownFrameGenerationStore };
        return gather.GatherAsync(request, null, Components.Cancellation);
    }

    /// <summary>The download entries in the cache named <paramref name="file"/>, unpacked folders left out.</summary>
    public int Downloads(string file) => GatherFiles.Downloads(Components.Net.CacheRoot, file);

    public void Dispose()
    {
        Components.Dispose();
        _own.Dispose();
    }
}

/// <summary>The releases on GitHub a gather bed serves.</summary>
internal static class GatherBedReleases
{
    /// <summary>The bridge's newest release on GitHub is <c>v2.0.0</c>, its add-on <paramref name="asset"/> served as <see cref="FetchFixtures.Addon64"/>.</summary>
    public static GatherBed Bridge(this GatherBed bed, string asset = "dlss5-bridge.addon64") => bed.Latest(ComponentRepositories.Bridge, "v2.0.0", (asset, FetchFixtures.Addon64));

    /// <summary>neural-upstream's newest release is <c>v1.1</c>, its <c>nvngx.dll.addon64</c> served as <see cref="FetchFixtures.Addon64"/>.</summary>
    public static GatherBed Upstream(this GatherBed bed) => bed.Latest(ComponentRepositories.Upstream, "v1.1", (ReleaseComponents.UpstreamAsset, FetchFixtures.Addon64));

    /// <summary>DXVK's newest release is <c>v2.7</c>, its archive holding each of its DLLs per architecture, naming its folder and name.</summary>
    public static GatherBed Dxvk(this GatherBed bed) => bed.Latest(ComponentRepositories.Dxvk, "v2.7", ("dxvk-2.7.tar.gz", FetchFixtures.DxvkArchive("2.7", file => GameFolders.Dll("dxvk " + file))));

    /// <summary>REFramework's nightly is <c>nightly-01</c>, its <c>REFramework.zip</c> holding <c>dinput8.dll</c>.</summary>
    public static GatherBed Reframework(this GatherBed bed) =>
        bed.Latest(ComponentRepositories.Reframework, "nightly-01", ("REFramework.zip", GatherFiles.Zip((KnownFiles.Dinput8, GatherFiles.Dll("REFramework")))));

    /// <summary>
    /// The default OptiScaler build's newest release is <see cref="GatherBed.OptiScalerTag"/>, its package holding the DLL, the
    /// settings file the tests' packages ship (<see cref="CachedComponents.OptiScalerIniText"/>) and the first of the two FSR
    /// libraries.
    /// </summary>
    public static GatherBed OptiScaler(this GatherBed bed) =>
        bed.Latest(
            OptiScalerBuild.Default.Repository.ToString(),
            GatherBed.OptiScalerTag,
            ("OptiScaler-DLSSNR-v0.2.0.zip",
             GatherFiles.Zip(
                 (KnownFiles.OptiScalerDll, GatherFiles.Dll("OptiScaler")),
                 (KnownFiles.OptiScalerIni, Encoding.UTF8.GetBytes(CachedComponents.OptiScalerIniText)),
                 (OptiScalerIni.FrameGenerationLibraries[0], GatherFiles.Dll("loader")))));

    /// <summary>GITC-Uplift's captured list, its v2.1.0 zip as published and the sums file listing it.</summary>
    public static GatherBed Uplift(this GatherBed bed)
    {
        byte[] zip = FetchFixtures.UpliftArchive();
        _ = bed.Components.Fixture(ComponentsBed.ApiList(ComponentRepositories.Uplift, ListedComponents.UpliftReleases), "gitc-uplift-releases.json");
        _ = bed.Components.Server.AnswerBytes(ComponentsBed.Download(ComponentRepositories.Uplift, "v2.1.0", "GITC-Uplift-2.1.0.zip"), zip);
        _ = bed.Components.Server.Answer(ComponentsBed.Download(ComponentRepositories.Uplift, "v2.1.0", "SHA256SUMS.txt"), System.Net.HttpStatusCode.OK, FetchFixtures.UpliftSums(zip));
        return bed;
    }

    /// <summary>The optiscaler route gathered with dlssg_for_sm86 chosen, the tool's copy of the files kept in <paramref name="store"/>.</summary>
    public static Task<GatheredFiles> GatherSm86Async(this GatherBed bed, string store) =>
        bed.GatherAsync(read => read with { OwnFrameGeneration = OwnFrameGeneration.Sm86 }, RouteId.OptiScaler, ownFrameGenerationStore: store);

    /// <summary>The pinned Remix runtime release, <see cref="ListedComponents.RemixRuntimePin"/>, its two files served as lunks' build, each naming <paramref name="marker"/>.</summary>
    public static GatherBed RemixRuntime(this GatherBed bed, string marker = "") =>
        bed.Pinned(ComponentRepositories.RemixRuntime, ListedComponents.RemixRuntimePin, [.. ListedComponents.RemixRuntimeFiles.Select(file => (file, GatherFiles.Dll("lunks " + file + marker)))]);

    /// <summary>RTX40MFG-Unlock's pinned release, its universal zip holding <paramref name="files"/> (all of the release's by default).</summary>
    public static GatherBed Mfg(this GatherBed bed, IEnumerable<string>? files = null) =>
        bed.Pinned(
            ComponentRepositories.Mfg,
            ListedComponents.MfgPin,
            ($"Universal-RTX-40-MFG-Unlock-{ListedComponents.MfgPin}.zip", GatherFiles.Zip([.. (files ?? ListedComponents.MfgFiles).Select(file => (file, GatherFiles.Dll(file)))])));

    /// <summary>Ultimate ASI Loader's pinned release, its 64-bit zip holding the loader as <c>dinput8.dll</c>.</summary>
    public static GatherBed AsiLoader(this GatherBed bed) =>
        bed.Pinned(ComponentRepositories.AsiLoader, ListedComponents.AsiLoaderPin, ("Ultimate-ASI-Loader_x64.zip", GatherFiles.Zip((KnownFiles.Dinput8, GatherFiles.Dll("loader")))));

    /// <summary><paramref name="repository"/>'s newest release is <paramref name="tag"/>, each of its assets served as its data.</summary>
    public static GatherBed Latest(this GatherBed bed, string repository, string tag, params (string Name, byte[] Data)[] assets) =>
        bed.Release(repository, "/latest", tag, assets);

    // repository's release tagged tag, asked by its tag (the pins), each asset served as its data.
    private static GatherBed Pinned(this GatherBed bed, string repository, string tag, params (string Name, byte[] Data)[] assets) =>
        bed.Release(repository, "/tags/" + tag, tag, assets);

    // repository's release tag, answered at the API path asked, each asset served as its data.
    private static GatherBed Release(this GatherBed bed, string repository, string asked, string tag, (string Name, byte[] Data)[] assets)
    {
        _ = bed.Components.Json(ComponentsBed.Api(repository, asked), ReleaseJsonText.Release(repository, tag, 0, [.. assets.Select(asset => asset.Name)]));
        foreach ((string name, byte[] data) in assets)
        {
            _ = bed.Components.Server.AnswerBytes(ComponentsBed.Download(repository, tag, name), data);
        }

        return bed;
    }
}

/// <summary>What a test does with a gather bed besides a whole gather.</summary>
internal static class GatherBedRuns
{
    /// <summary>Component <paramref name="id"/> gathered on its own, as its source resolves it.</summary>
    public static async Task<GatheredFiles> GatherComponentAsync(this GatherBed bed, string id)
    {
        BuildFetch fetch = Fetch(bed, null);
        await Releases(bed, fetch).ComponentAsync(await bed.Components.Resolve(id));
        return fetch.Gathered;
    }

    /// <summary>Component <paramref name="id"/> gathered on its own as an extra the install carries on without, every download filling the drive.</summary>
    public static async Task<GatheredFiles> GatherExtraOnAFullDriveAsync(this GatherBed bed, string id)
    {
        BuildFetch fetch = Fetch(bed, FillingTheDrive());
        await Releases(bed, fetch).OptionalAsync(await bed.Components.Resolve(id));
        return fetch.Gathered;
    }

    /// <summary>The requests made for the mirror's release <paramref name="tag"/>'s zip.</summary>
    public static int RequestsForMirror(this GatherBed bed, string tag) => bed.Components.Server.RequestsTo(ComponentsBed.Download(ComponentRepositories.Mirror, tag, tag + ".zip"));

    /// <summary>Each component's id and version, sorted by id, as <c>id=version</c> joined by <c>, </c>.</summary>
    public static string Versions(GatheredFiles files) => string.Join(", ", files.Versions.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"));

    /// <summary>The bytes of the file <paramref name="file"/> of <paramref name="id"/> was gathered as.</summary>
    public static byte[] Read(GatheredFiles files, string id, string file) => File.ReadAllBytes(PathOf(files, id, file));

    /// <summary>Whether component <paramref name="id"/>'s package holds a file whose path ends in <paramref name="ending"/>, there in the cache.</summary>
    public static async Task<bool> HoldsAsync(GatheredFiles files, string id, string ending, CancellationToken cancellationToken) =>
        (await files.MembersAsync(id, cancellationToken))!.Any(member => member.Path.EndsWith(ending, StringComparison.Ordinal) && File.Exists(member.Cached));

    /// <summary>The file <paramref name="file"/> of <paramref name="id"/> was gathered at, full.</summary>
    public static string PathOf(GatheredFiles files, string id, string file) => ((CachedSource)files.Of(id, file).Source).Path;

    // A fetch on bed's network, its downloads reporting to progress.
    private static BuildFetch Fetch(GatherBed bed, IProgress<DownloadProgress>? progress) => new(bed.Components.Files, new GatheredFiles(), progress, bed.Components.Cancellation);

    // The release part of a native gather with the default settings, through fetch.
    private static ReleaseGather Releases(GatherBed bed, BuildFetch fetch) =>
        new(fetch, GatherRequests.Of(RouteId.Native, GatherFiles.Rtx50Game, RouteSettings.Default), RouteSettings.Default, bed.Components.Cancellation);

    // Downloads that fail as a write to a full drive does.
    private static FullDrive FillingTheDrive() => new(new IOException("full", DiskFullPoints.Code(DiskFullError.Windows112)));
}

/// <summary>The files a gather bed serves.</summary>
internal static class GatherFiles
{

    /// <summary>A 64-bit DLL large enough for NVIDIA's raw-file checks, naming <paramref name="text"/>.</summary>
    public static byte[] Dll(string text) => [.. GameFolders.Dll(text), .. new byte[NvidiaFiles.MinRawSize]];

    /// <summary>A <c>nvngx_dlssnr.dll</c> whose fatbin carries code for <paramref name="architectures"/>.</summary>
    public static byte[] Dlssnr(params int[] architectures) => [.. Dll("dlssnr"), .. FatbinTests.FatbinBytes(24, architectures)];

    /// <summary>The tool's copy of dlssg_for_sm86's files: <c>version.dll</c> holding <paramref name="dll"/>, and its <c>dlssg_sm86.ini</c>.</summary>
    public static GameTree OwnStore(byte[] dll) =>
        GameTree.Of(TreeFile.Bytes(@"sm86\version.dll", dll), TreeFile.Text(@"sm86\dlssg_sm86.ini", "[dlssg]\r\n"));

    public static byte[] Zip(params (string Name, byte[] Data)[] members) =>
        FetchFixtures.Archive(ArchiveFormat.Zip, [.. members.Select(member => new TestMember(member.Name, member.Data))]);

    public static string NvidiaRaw(string file, string tag = "v310.9.16") => GitHubSource.Parse(ComponentRepositories.Nvidia).Repository.RawFile(tag, NvidiaRuntimes.Folder + "/" + file).ToString();

    /// <summary>The same game on an RTX 3070.</summary>
    public static RouteFacts Rtx30Game => Rtx50Game with { Gpu = RouteFactsBeds.Card(0x10DE, "NVIDIA GeForce RTX 3070") };

    /// <summary>A 64-bit game on an RTX 5070, shipping DLSS and ray reconstruction.</summary>
    public static RouteFacts Rtx50Game =>
        RouteFactsBeds.Game(ownDlss: true, rayReconstruction: true, executable: "Game.exe") with { Gpu = RouteFactsBeds.Card(0x10DE, "NVIDIA GeForce RTX 5070") };

    /// <summary>The mirror lists <paramref name="releases"/>, newest first, each one zip asset holding the release's member.</summary>
    public static void ServeMirror(ComponentsBed components, (string Tag, string Member, byte[] Data)[] releases)
    {
        foreach (string pin in RenodxPins.Tags)
        {
            components.Server.Answer(MirrorBed.ApiTag(pin), System.Net.HttpStatusCode.NotFound, /*lang=json,strict*/ """{"message":"Not Found"}""");
        }

        _ = components.Json(MirrorBed.Api, ReleaseJsonText.List([.. releases.Select((release, age) => ReleaseJsonText.Release(ComponentRepositories.Mirror, release.Tag, age, release.Tag + ".zip"))]));
        foreach ((string tag, string member, byte[] data) in releases)
        {
            _ = components.Server.AnswerBytes(ComponentsBed.Download(ComponentRepositories.Mirror, tag, tag + ".zip"), Zip((member, data)));
        }
    }

    /// <summary>NVIDIA's latest release is <c>v310.9.16</c>, its raw runtimes served as <paramref name="dll"/>.</summary>
    public static void ServeNvidia(ComponentsBed components, byte[] dll)
    {
        components.Server.Redirect(MirrorBed.NvidiaLatest, MirrorFixtures.NvidiaLatestLocation());
        foreach (string file in new[] { "nvngx_dlss.dll", "nvngx_dlssd.dll" })
        {
            _ = components.Server.AnswerBytes(NvidiaRaw(file), dll);
        }
    }

    public static int Downloads(string cacheRoot, string file) =>
        Directory.EnumerateFiles(cacheRoot, "*", SearchOption.AllDirectories)
            .Count(path => !path.Contains("unpacked", StringComparison.Ordinal) && path.EndsWith(file, StringComparison.Ordinal));
}

/// <summary>Gather requests as an install builds them: the settings as the route reads them, and its components.</summary>
internal static class GatherRequests
{
    /// <summary>What a gather of <paramref name="route"/> on <paramref name="facts"/> with the person's <paramref name="settings"/> fetches for.</summary>
    public static GatherRequest Of(RouteId route, RouteFacts facts, RouteSettings settings) =>
        new(route, facts, ShownSettings.Reset(route, facts, settings), RouteComponents.For(route, facts, settings));
}
