using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Components.Sources;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>"Check versions": each recorded component against what installing again would take now, said only.</summary>
[TestClass]
public sealed class VersionCheckTests(TestContext testContext)
{
    private static readonly string[] _executables = ["a.exe", "b.exe", "c.exe"];

    private static readonly string _lumenite = new('0', 40);

    [TestMethod]
    public async Task Each_label_shape_is_behind_current_different_or_not_compared()
    {
        using VersionBed bed = new VersionBed(testContext).RenodxMirror();
        _ = bed.Sources.Upstream().Lumenite();
        string native = bed.Game(VersionRecords.Record(
            RouteId.Native,
            RouteSettings.Default with { RayReconstructionLabel = "310.9.16" },
            ("reshade", "6.7.0"),
            ("dlss", "310.9.16"),
            ("dlssd", "latest"),
            ("renodx", "4.55")));
        string upstream = bed.Game(VersionRecords.Record(RouteId.Upstream, null, ("upstream", "v0.15.1"), ("reframework", "nightly")));
        string feeder = bed.Game(VersionRecords.Record(RouteId.Feeder, null, ("lumenite", _lumenite)));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(
            [(native, GatherFiles.Rtx50Game), (upstream, GatherFiles.Rtx50Game with { IsReEngine = true }), (feeder, GatherFiles.Rtx50Game)]);

        Assert.AreEqual(
            "reshade 6.7.0 -> 6.8.0 Behind | dlss 310.9.16 -> 310.9.16 Current | dlssd latest -> - NotCompared | renodx 4.55 -> 4.70 Behind",
            VersionRecords.Describe(games[0]));
        Assert.AreEqual("upstream v0.15.1 -> v1.1 Behind | reframework nightly -> - NotCompared", VersionRecords.Describe(games[1]));
        Assert.AreEqual($"lumenite {_lumenite} -> {ComponentsBed.Commit} Different", VersionRecords.Describe(games[2]));
        Assert.AreEqual(
            "2 of 3 components have a newer version | 1 of 1 components have a newer version | all 1 components are current",
            VersionRecords.Summaries(games));
        Assert.AreEqual(2, games[0].UpdateCount);
    }

    [TestMethod]
    public async Task Every_part_at_its_newest_is_current()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.UsualMirror();
        string game = bed.Game(VersionRecords.Record(RouteId.Native, null, ("reshade", "6.8.0"), ("dlss", "310.9.16")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("all 2 components are current", checkedGame.Summary);
        Assert.AreEqual(0, checkedGame.UpdateCount);
    }

    [TestMethod]
    public async Task The_cards_runtime_and_the_persons_own_files_are_never_compared()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.UsualMirror();
        string native = bed.Game(VersionRecords.Record(RouteId.Native, RouteSettings.Default with { RenodxFile = bed.Sources.OwnAddon }, ("dlssnr", "310.8.0-RTX40"), ("renodx", "own file")));
        string optiScaler = bed.Game(VersionRecords.Record(RouteId.OptiScaler, RouteSettings.Default with { OwnFrameGeneration = OwnFrameGeneration.Sm86 }, ("own_fg", "sm86")));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(native, optiScaler);

        Assert.AreEqual("dlssnr 310.8.0-RTX40 -> - NotCompared | renodx own file -> - NotCompared", VersionRecords.Describe(games[0]));
        Assert.AreEqual("own_fg sm86 -> - NotCompared", VersionRecords.Describe(games[1]));
        Assert.AreEqual("nothing recorded to check | nothing recorded to check", VersionRecords.Summaries(games));
    }

    [TestMethod]
    public async Task A_runtime_the_gather_falls_back_to_is_current_and_an_older_one_behind()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.Mirror(
        [
            .. GatherBed.UsualRows,
            ("dlss-310.9.15", "nvngx_dlss.dll", GatherFiles.Dll("mirror dlss 310.9.15")),
            ("dlss-310.9.10", "nvngx_dlss.dll", GatherFiles.Dll("mirror dlss 310.9.10")),
        ]);
        string fallback = bed.Game(VersionRecords.Record(RouteId.Native, null, ("dlss", "310.9.15")));
        string older = bed.Game(VersionRecords.Record(RouteId.Native, null, ("dlss", "310.9.10")));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(fallback, older);

        Assert.AreEqual("dlss 310.9.15 -> 310.9.15 Current", VersionRecords.Describe(games[0]), "310.9.16's host blocked, the gather takes 310.9.15");
        Assert.AreEqual("dlss 310.9.10 -> 310.9.16 Behind", VersionRecords.Describe(games[1]));
    }

    [TestMethod]
    public async Task The_cards_runtime_asks_for_nothing_even_with_the_mirror_down()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.Components.Unreachable(MirrorBed.Api);
        string game = bed.Game(VersionRecords.Record(RouteId.Native, null, ("dlssnr", "310.9.16-nvidia")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("dlssnr 310.9.16-nvidia -> - NotCompared", VersionRecords.Describe(checkedGame));
        Assert.IsTrue(bed.NothingAsked);
    }

    [TestMethod]
    public async Task A_part_installing_again_would_not_take_is_not_compared_nor_asked_for()
    {
        using VersionBed bed = new(testContext);
        string game = bed.Game(VersionRecords.Record(RouteId.Native, RouteSettings.Default with { MultiFrameGeneration = true }, ("mfg", "1.0.0")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("mfg 1.0.0 -> - NotCompared", VersionRecords.Describe(checkedGame), "an RTX 50 card takes no RTX 40 unlock");
        Assert.IsTrue(bed.NothingAsked);
    }

    [TestMethod]
    public async Task The_renodx_pin_is_current_on_a_faulting_driver_and_an_OpenGL_game_compares_with_its_own_pin()
    {
        using VersionBed bed = new VersionBed(testContext).RenodxMirror();
        string faulting = bed.Game(VersionRecords.Record(RouteId.Native, null, ("renodx", "4.55")));
        string openGl = bed.Game(VersionRecords.Record(RouteId.Native, null, ("renodx", "4.55")));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync([(faulting, VersionRecords.DriverFault), (openGl, VersionRecords.OpenGl)]);

        Assert.AreEqual("renodx 4.55 -> 4.55 Current", VersionRecords.Describe(games[0]), "4.70 is listed, but driver 616.64 takes 4.55");
        Assert.AreEqual("renodx 4.55 -> 4.60 Behind", VersionRecords.Describe(games[1]));
    }

    [TestMethod]
    public async Task An_OptiScaler_fork_compares_with_its_own_newest()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.Components.Fixture(OptiScalerFixtures.List(OptiScalerBuild.Wilsjo2), "optiscaler-wilsjo2-releases.json");
        string game = bed.Game(VersionRecords.Record(RouteId.OptiScaler, RouteSettings.Default with { OptiScalerBuild = OptiScalerBuildKey.Wilsjo2 }, ("optiscaler", "v0.9.5")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("optiscaler v0.9.5 -> v0.10.0 Behind", VersionRecords.Describe(checkedGame), "Dagherbou's releases are never asked for");
    }

    [TestMethod]
    public async Task A_feeder_test_build_installed_as_newest_release_needs_installing_again()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.Feeder("v2.0.0");
        string newest = bed.Game(VersionRecords.Record(RouteId.Feeder, null, ("feeder", "v1.16.0-beta.6")));
        string prerelease = bed.Game(VersionRecords.Record(RouteId.Feeder, RouteSettings.Default with { FeederBuild = FeederChoice.NewestPrerelease }, ("feeder", "v1.16.0-beta.6")));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(newest, prerelease);

        Assert.AreEqual("this is a test build - 'newest release' no longer picks one; install again", Assert.ContainsSingle(games[0].Components).Note);
        Assert.AreEqual("1 of 1 components need installing again", games[0].Summary);
        Assert.IsNull(Assert.ContainsSingle(games[1].Components).Note, "the person chose test builds");
        Assert.AreEqual("1 of 1 components have a newer version", games[1].Summary);
    }

    [TestMethod]
    public async Task A_feeder_test_build_that_newest_release_still_resolves_to_is_current()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.OnlyFeederBetas();
        string game = bed.Game(VersionRecords.Record(RouteId.Feeder, null, ("feeder", "v1.16.0-beta.6")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("feeder v1.16.0-beta.6 -> v1.16.0-beta.6 Current", VersionRecords.Describe(checkedGame));
        Assert.IsNull(checkedGame.Components[0].Note);
        Assert.AreEqual("all 1 components are current", checkedGame.Summary);
    }

    [TestMethod]
    public async Task Three_games_needing_the_same_components_resolve_each_once()
    {
        using VersionBed bed = new VersionBed(testContext).RenodxMirror();
        _ = bed.Sources.Bridge();
        InstallRecord record = VersionRecords.Record(RouteId.Bridge, null, ("reshade", "6.7.0"), ("bridge", "v1.0.0"), ("renodx", "4.60"));

        IReadOnlyList<GameVersions> checks = await bed.CheckAsync(bed.Games(record, _executables));

        Assert.AreEqual("3 of 3 components have a newer version | 3 of 3 components have a newer version | 3 of 3 components have a newer version", VersionRecords.Summaries(checks));
        Assert.AreEqual("1, 1, 1", bed.Requests("https://reshade.me/", ComponentsBed.Api(ComponentRepositories.Bridge, "/latest"), MirrorBed.Api));
    }

    [TestMethod]
    public async Task A_component_its_source_cannot_resolve_is_left_out_logged_and_asked_for_once()
    {
        using VersionBed bed = new(testContext);
        _ = bed.Sources.Components.NoReleaseData(ComponentRepositories.Bridge);
        string first = bed.Game(VersionRecords.Record(RouteId.Bridge, null, ("reshade", "6.7.0"), ("bridge", "v1.0.0")));
        string second = bed.Game(VersionRecords.Record(RouteId.Bridge, null, ("reshade", "6.8.0"), ("bridge", "v1.0.0")));

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(first, second);

        Assert.AreEqual("reshade 6.7.0 -> 6.8.0 Behind | bridge v1.0.0 -> - Unresolved", VersionRecords.Describe(games[0]));
        Assert.AreEqual("1 of 1 components have a newer version", games[0].Summary);
        Assert.AreEqual("all 1 components are current", games[1].Summary);
        Assert.AreEqual("1", bed.Requests(ComponentsBed.Api(ComponentRepositories.Bridge, "/latest")), "a failure is kept for the check");
        StringAssert.StartsWith(bed.LastLogged, "check versions: bridge could not be resolved", StringComparison.Ordinal);
    }
}

/// <summary>"Check versions": the record's files against the folder, and the records it does not compare.</summary>
[TestClass]
public sealed class VersionCheckFolderTests(TestContext testContext)
{
    private static readonly byte[] _ours = GameFolders.Dll("ours");

    [TestMethod]
    public async Task Component_files_gone_or_changed_are_one_line_each_naming_three()
    {
        using VersionBed bed = new(testContext);
        string game = bed.Game(
            Recorded.Install("", OursAt("a.dll"), OursAt("b.dll"), OursAt("c.dll"), ConfigAt("ReShade.ini"), OursAt("m1.dll"), OursAt("m2.dll"), OursAt("m3.dll"), CompilerAside()),
            TreeFile.Bytes("a.dll", _ours),
            TreeFile.Bytes("c.dll", GameFolders.Dll("a game update")),
            TreeFile.Bytes("d3dcompiler_47.dll", GameFolders.Dll("the game's own, back")));

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual(
            "files in the game folder: 4 missing - install again [b.dll, m1.dll, m2.dll] | files in the game folder: 1 changed since this tool wrote them - install again [c.dll]",
            VersionRecords.DescribeFiles(checkedGame));
        Assert.AreEqual(2, checkedGame.UpdateCount);
        Assert.AreEqual(
            "files in the game folder: 4 missing - install again; files in the game folder: 1 changed since this tool wrote them - install again",
            checkedGame.Summary);
    }

    [TestMethod]
    public async Task With_a_stale_component_the_summary_is_the_components_and_the_files_line_still_counts()
    {
        using VersionBed bed = new(testContext);
        string game = bed.Game(VersionRecords.Record(RouteId.Native, null, ("reshade", "6.7.0")) with { Entries = [OursAt("a.dll")] });

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.AreEqual("1 of 1 components have a newer version", checkedGame.Summary);
        Assert.AreEqual(2, checkedGame.UpdateCount);
    }

    [TestMethod]
    public async Task A_record_whose_route_this_version_no_longer_knows_is_not_compared_and_says_it_cannot_compare()
    {
        using VersionBed bed = new(testContext);
        string game = bed.Game(VersionRecords.Record(RouteId.Native, null, ("reshade", "6.7.0")).WithUnknownReplay());

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.IsTrue(checkedGame is { Outcome: VersionCheckOutcome.ReplayUnknown, Components.Count: 0, Files.Count: 0, UpdateCount: 0 });
        Assert.Contains("check versions cannot compare it", bed.LastLogged);
        Assert.AreEqual("cannot compare: this folder was set up with a route or settings this version no longer knows", checkedGame.Summary);
        Assert.IsTrue(bed.NothingAsked);
        bed.AssertUnchanged();
    }

    [TestMethod]
    public async Task No_record_an_unreadable_one_and_an_interrupted_one_are_not_compared_nor_written_nor_asked_for()
    {
        using VersionBed bed = new(testContext);
        string none = bed.Game(null);
        string unreadable = bed.UnreadableGame();
        string interrupted = bed.Game(VersionRecords.Record(RouteId.Native, null, ("reshade", "6.7.0")) with { State = RecordState.Installing });

        IReadOnlyList<GameVersions> games = await bed.CheckAsync(none, unreadable, interrupted);

        Assert.AreEqual("NoRecord, Unreadable, Interrupted", VersionRecords.Outcomes(games));
        Assert.IsTrue(games.All(game => game is { Components.Count: 0, Files.Count: 0, UpdateCount: 0, Summary: "nothing recorded to check" }));
        Assert.IsTrue(bed.NothingAsked);
        bed.AssertUnchanged();
    }

    private static RecordEntry OursAt(string path) => Recorded.Ours(path, FileFacts.Of(_ours));

    private static RecordEntry ConfigAt(string path) => new(path, EntryClass.Config, EntryState.Written, FileFacts.Of(_ours), null);

    // The game's compiler, moved aside; a file is back at its path.
    private static RecordEntry CompilerAside() =>
        new("d3dcompiler_47.dll", EntryClass.Component, EntryState.MovedAside, null, new(FileFacts.Of(_ours), FileAttributes.Normal, DateTime.UnixEpoch, BackupKind.Dlss5Off));
}
