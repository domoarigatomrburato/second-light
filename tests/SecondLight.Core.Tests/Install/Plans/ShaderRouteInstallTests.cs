using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Archives;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The feeder and the standalone route on the transaction: the gathered plan installed, a switch between the two, and uninstall.</summary>
[TestClass]
public sealed class ShaderRouteInstallTests(TestContext testContext)
{
    // The split layout's files, and the standalone add-on's, that the other route must not leave behind.
    private static readonly string[] _hostFiles = ["dlss5-feed-helper.addon64", "host64/dlss5-feed-host64.exe", "host64/dxgi.dll", "host64/ReShade.ini", "host64/renodx-dlss5.addon64", "host64/nvngx_dlssnr.dll"];
    private static readonly string[] _standaloneFiles = ["standalone-dlssnr.addon64", "nvngx.dll", "reshade-shaders/Shaders/DLSS5_AIO_Feed.fx"];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_feeders_split_layout_is_installed_host_and_all()
    {
        using PlanBed bed = Helper();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));

        Assert.IsTrue(bed.Bed.Holds("host64/dlss5-feed-host64.exe", CachedComponents.Bytes("feeder", "dlss5-feed-host64.exe")));
        Assert.IsTrue(bed.Bed.Holds("reshade-shaders/Shaders/include/lumenite_Compute.fxh", CachedComponents.Bytes("lumenite", "lumenite_Compute.fxh")));
        Assert.AreEqual("", Missing(bed, _hostFiles));
    }

    [TestMethod]
    public async Task The_standalone_route_is_installed_with_VORT_includes_from_its_archive()
    {
        using PlanBed bed = new();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Standalone, Ct));

        Assert.AreEqual("", Missing(bed, [.. _standaloneFiles, "nvngx_dlssg.dll", .. CachedComponents.VortIncludes.Select(include => ShaderRouteLines.Includes + include)]));
        Assert.IsTrue(bed.Bed.Holds(ShaderRouteLines.Includes + "vort_Common.fxh", CachedComponents.Bytes("vort", "Shaders/Includes/vort_Common.fxh")));
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)] // Three full transactions.
    public async Task Switching_from_the_feeder_to_standalone_and_back_leaves_nothing_of_the_other_route()
    {
        using PlanBed bed = Helper();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Standalone, Ct));
        string feederLeft = Present(bed, _hostFiles);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));

        Assert.AreEqual("", feederLeft);
        Assert.AreEqual("", Present(bed, _standaloneFiles));
        Assert.AreEqual("", Missing(bed, _hostFiles));
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)] // Up to three full transactions.
    [DataRow(new[] { RouteId.Feeder }, DisplayName = "the feeder")]
    [DataRow(new[] { RouteId.Standalone }, DisplayName = "standalone")]
    [DataRow(new[] { RouteId.Feeder, RouteId.Standalone }, DisplayName = "the feeder, then standalone: the emptied host64 is still the install's")]
    public async Task Uninstalling_leaves_the_folder_as_it_was(RouteId[] routes)
    {
        using PlanBed bed = Helper();
        TreeSnapshot before = bed.Bed.Snapshot();
        foreach (RouteId route in routes)
        {
            Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(route, Ct));
        }

        _ = await bed.Bed.UninstallFinishedAsync(Ct);

        before.AssertSame(bed.Bed.Snapshot());
        Assert.IsFalse(HasHostFolder(bed), "host64 goes with its files");
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two full transactions.
    [DataRow(@".\presets\Mine.ini", DisplayName = "a preset in the game's folder, which the feeder edits")]
    [DataRow(@"..\Shared\Mine.ini", DisplayName = "a preset outside, which ours replaces in ReShade.ini")]
    public async Task Uninstalling_the_feeder_hands_back_the_persons_ReShade_ini_and_preset(string preset)
    {
        using PlanBed bed = new(
            TreeFile.Text("ReShade.ini", $"[GENERAL]\nEffectSearchPaths=C:\\mine\\**\nPresetPath={preset}\n"),
            TreeFile.Text("presets/Mine.ini", "Techniques=SMAA@SMAA.fx\n"));
        TreeSnapshot before = bed.Bed.Snapshot();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Feeder, Ct));

        _ = await bed.Bed.UninstallFinishedAsync(Ct);

        before.AssertSame(bed.Bed.Snapshot());
    }

    // A 64-bit game, its own DLSS and frame generation beside it, with the feeder's helper process asked for.
    private static PlanBed Helper() =>
        new(PlanFolders.GameDlss, PlanFolders.GameDlssg) { Settings = RouteSettings.Default with { HelperProcess = true } };

    private static bool HasHostFolder(PlanBed bed) => Directory.Exists(bed.Tree.PathOf("host64"));

    private static string Missing(PlanBed bed, IEnumerable<string> files) => string.Join(", ", files.Where(file => !bed.Bed.Exists(file)));

    private static string Present(PlanBed bed, IEnumerable<string> files) => string.Join(", ", files.Where(bed.Bed.Exists));
}

/// <summary>The preview of the standalone route's VORT includes: listed from a kept archive, a pattern without one.</summary>
[TestClass]
public sealed class ShaderRoutePreviewTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_preview_lists_VORT_includes_from_a_kept_archive_and_its_pattern_without_one()
    {
        using PlanBed bed = new();
        using CacheBed cache = new(testContext);
        InstallPlan preview = await bed.PlanAsync(Ct, PreviewFiles.Instance, RouteId.Standalone);

        InstallPlan absent = await VortArchive.ExpandAsync(preview, cache, Ct);
        VortArchive.Keep(cache);
        InstallPlan kept = await VortArchive.ExpandAsync(preview, cache, Ct);

        Assert.Contains("PlacePattern " + ShaderRouteLines.Includes + "*.fxh", absent.Lines());
        Assert.IsTrue(absent.NeedsGathering);
        Assert.Contains($"place {ShaderRouteLines.Includes}vort_Common.fxh, place {ShaderRouteLines.Includes}vort_Motion_UI.fxh, place reshade-shaders/Textures/vort_BlueNoise.png", kept.Group("Placing the shaders"));
        Assert.DoesNotContain("PlacePattern", kept.Lines());
        Assert.Contains(ShaderRouteLines.Includes + "vort_Motion_UI.fxh", await bed.PreviewedAsync(kept, Ct));
    }
}

/// <summary>VORT's archive kept in a download cache, as an earlier install left it, and a preview expanded over the cache.</summary>
internal static class VortArchive
{
    /// <summary>Keeps VORT's archive at a commit in <paramref name="cache"/>: its motion shader, its includes, its texture.</summary>
    public static void Keep(CacheBed cache)
    {
        const string name = "vort_Shaders-abc.zip";
        string entry = CacheKeys.FileEntry(cache.Bed.CacheRoot, new Uri("https://codeload.github.com/vortigern11/vort_Shaders/zip/abc"), name, CacheFixtures.ZipVerification);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(entry)!);
        TestArchives.Write(ArchiveFormat.Zip, entry, [.. CachedComponents.VortMembers.Select(path => TestMember.Text("vort_Shaders-abc/" + path, path))]);
    }

    /// <summary><paramref name="plan"/> expanded over the downloads <paramref name="cache"/> keeps, as the preview does.</summary>
    public static Task<InstallPlan> ExpandAsync(InstallPlan plan, CacheBed cache, CancellationToken cancellationToken) =>
        PatternExpansion.ExpandAsync(plan, new KeptPackages(cache.Cache, PatternComponents.KeptDownloads), cancellationToken);
}
