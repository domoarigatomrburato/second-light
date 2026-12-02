using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Archives;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// A refusal bed whose plan places a test-only shader pack by pattern (<c>reshade-shaders/Shaders/*</c> from the package's
/// <c>Shaders</c> folder), with a download cache that may keep the pack from an earlier install.
/// </summary>
internal sealed class PatternBed(TestContext context, params IEnumerable<TreeFile> files) : IDisposable
{
    /// <summary>The test-only component.</summary>
    public const string Pack = "test_shader_pack";

    /// <summary>The files the pattern places, in the package's order.</summary>
    public const string Placed = "reshade-shaders/Shaders/a.fx, reshade-shaders/Shaders/sub/b.fxh";

    /// <summary>The size of <c>a.fx</c>: half the record's margin, so the drive of <see cref="Tight"/> takes the preview and not the files.</summary>
    public const int BigSize = 1024 * 1024;

    /// <summary>The package's files: the shaders, and what the pattern leaves out.</summary>
    public static TestMember[] Members { get; } =
    [
        new("ShaderPack-main/Shaders/a.fx", new byte[BigSize]),
        TestMember.Text("ShaderPack-main/Shaders/sub/b.fxh", "// b"),
        TestMember.Text("ShaderPack-main/Textures/t.png", "png"),
        TestMember.Text("ShaderPack-main/README.md", "readme"),
    ];

    public RefusalBed Refusal { get; } = new(files);

    public CacheBed Cache { get; } = new(context);

    /// <summary>A drive with room for the record's margin and a little more, not for <c>a.fx</c>.</summary>
    public static DriveSpace Tight => new("G:", (2 * InstallRecords.MaxBytes) + (BigSize / 4));

    /// <summary>The pack placed by pattern from its <paramref name="memberFolder"/> beside one add-on, on <paramref name="route"/>.</summary>
    public InstallPlan Plan(RouteId route = RouteId.Native, string memberFolder = "Shaders") =>
        Refusal.Bed.Plan(route, PlanBeds.Place("some.addon64", GameFolders.Dll("an add-on")), new PlacePattern("reshade-shaders/Shaders/*", Pack, memberFolder));

    /// <summary>The preview's packages: the pack's kept download named <c>shaderpack-*</c>.</summary>
    public KeptPackages Kept => new(Cache.Cache, new Dictionary<string, string>(StringComparer.Ordinal) { [Pack] = "shaderpack-*" });

    public void Dispose()
    {
        Refusal.Dispose();
        Cache.Dispose();
    }
}

/// <summary>What a pattern test does to its bed: the expansion, the preview and the checks, each in one call.</summary>
internal static class PatternBedRuns
{
    /// <summary>The plan with its pattern expanded over the cache's kept downloads, as the preview does.</summary>
    public static Task<InstallPlan> PreviewPlanAsync(this PatternBed bed, CancellationToken cancellationToken) =>
        PatternExpansion.ExpandAsync(bed.Plan(), bed.Kept, cancellationToken);

    /// <summary>Phase 1 over the bed's plan as the preview plans it, its pattern unexpanded.</summary>
    public static Task<InstallCheck> CheckPreviewAsync(this PatternBed bed, CancellationToken cancellationToken) =>
        bed.Refusal.CheckAsync(bed.Refusal.Request(bed.Plan()), cancellationToken);

    /// <summary>The preview of <see cref="PreviewPlanAsync"/>.</summary>
    public static async Task<InstallPreview> PreviewAsync(this PatternBed bed, CancellationToken cancellationToken) =>
        await bed.Refusal.PreviewAsync(bed.Refusal.Request(await bed.PreviewPlanAsync(cancellationToken)), cancellationToken);

    /// <summary><paramref name="plan"/> (the bed's own when null) expanded over <paramref name="gathered"/>.</summary>
    public static Task<InstallPlan> GatheredPlanAsync(this PatternBed bed, GatheredFiles gathered, CancellationToken cancellationToken, InstallPlan? plan = null) =>
        PatternExpansion.ExpandAsync(plan ?? bed.Plan(), gathered, cancellationToken);

    /// <summary>
    /// The check after the gather of <paramref name="plan"/> (the bed's own when null) over <paramref name="gathered"/>, for a game
    /// on <paramref name="api"/>.
    /// </summary>
    public static async Task<InstallCheck> CheckGatheredAsync(this PatternBed bed, GatheredFiles gathered, CancellationToken cancellationToken, InstallPlan? plan = null, GraphicsApi api = GraphicsApi.DX12)
    {
        BedRequest request = bed.Refusal.Request(await bed.GatheredPlanAsync(gathered, cancellationToken, plan)) with { Facts = RefusalGames.Facts with { Api = api } };
        return await bed.Refusal.CheckGatheredAsync(request, gathered, cancellationToken);
    }

    /// <summary>The gathered pack, with the ReShade version <paramref name="reShade"/> recorded.</summary>
    public static GatheredFiles GatheredWith(this PatternBed bed, string reShade)
    {
        GatheredFiles gathered = bed.Gathered();
        gathered.Version(ComponentIds.ReShade, reShade);
        return gathered;
    }

    /// <summary>The paths of the files the plan places in the shaders folder, joined.</summary>
    public static string Shaders(this InstallPlan plan) =>
        string.Join(", ", plan.Groups.SelectMany(group => group.Steps).OfType<PlaceFile>().Select(step => step.Path).Where(path => path.StartsWith("reshade-shaders/", StringComparison.Ordinal)));
}

/// <summary>The pack as the cache holds it: kept from an earlier install, or gathered.</summary>
internal static class PatternPackages
{
    /// <summary>Keeps the pack in the cache as an earlier install's download of <paramref name="format"/>.</summary>
    public static void Keep(this PatternBed bed, ArchiveFormat format)
    {
        string name = format == ArchiveFormat.Zip ? "shaderpack-1.0.zip" : "shaderpack-1.0.7z";
        string entry = CacheKeys.FileEntry(bed.Cache.Bed.CacheRoot, new Uri("https://example.test/" + name), name, CacheFixtures.ZipVerification);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(entry)!);
        TestArchives.Write(format, entry, PatternBed.Members);
    }

    /// <summary>The pack gathered: its files unpacked in the cache, recorded as the package's.</summary>
    public static GatheredFiles Gathered(this PatternBed bed)
    {
        string folder = Path.Combine(bed.Cache.Bed.CacheRoot, "unpacked", "pack");
        GatheredFiles gathered = new();
        foreach (TestMember member in PatternBed.Members)
        {
            string full = Path.Combine(folder, member.Name);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, member.Data.ToArray());
        }

        gathered.AddMembers(PatternBed.Pack, ComponentLayout.Unpacked(folder));
        return gathered;
    }

}
