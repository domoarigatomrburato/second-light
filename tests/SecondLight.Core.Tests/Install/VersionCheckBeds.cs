using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Components.Sources;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>Game folders holding records, and the gather's fake network for the sources.</summary>
internal sealed class VersionBed : IDisposable
{
    private readonly List<(GameTree Tree, TreeSnapshot Before)> _games = [];

    public VersionBed(TestContext context)
    {
        Sources = new GatherBed(context);
        _ = Sources.Components.Unreachable(MirrorBed.NvidiaLatest);
    }

    public GatherBed Sources { get; }

    public FakeLogger Log { get; } = new();

    /// <summary>The usual mirror with Krish's <c>renodx-dlss5</c> builds, newest first: 4.70, then the two pinned ones.</summary>
    public VersionBed RenodxMirror()
    {
        _ = Sources.Mirror(
        [
            .. GatherBed.UsualRows,
            ("renodx-dlss5-4.70", "renodx-dlss5.addon64", GatherFiles.Dll("Krish's 4.70")),
            ("renodx-dlss5-4.60", "renodx-dlss5.addon64", GatherFiles.Dll("Krish's 4.60")),
            ("renodx-dlss5-4.55", "renodx-dlss5.addon64", GatherFiles.Dll("Krish's 4.55")),
        ]);
        return this;
    }

    /// <summary>The requests made for each of <paramref name="urls"/>, joined by <c>, </c>.</summary>
    public string Requests(params string[] urls) => string.Join(", ", urls.Select(Sources.Components.Server.RequestsTo));

    /// <summary>Whether no request at all was made.</summary>
    public bool NothingAsked => Sources.Components.Server.Requests.Count == 0;

    /// <summary>The last line logged.</summary>
    public string LastLogged => Log.LatestRecord.Message;

    /// <summary>A game folder holding a record that is not JSON; its path.</summary>
    public string UnreadableGame() => Game(null, TreeFile.Text(RecordNames.InstallRecord, "{ not a record"));

    /// <summary>One game folder per executable, each holding <paramref name="record"/>, and the game read with that executable.</summary>
    public (string Folder, RouteFacts Facts)[] Games(InstallRecord record, IEnumerable<string> executables) =>
        [.. executables.Select(executable => (Game(record), GatherFiles.Rtx50Game with { ExecutableName = executable }))];

    /// <summary>A game folder holding <paramref name="files"/> and <paramref name="record"/> when given; its path.</summary>
    public string Game(InstallRecord? record, params TreeFile[] files)
    {
        var tree = GameTree.Of(files);
        if (record is not null)
        {
            Recorded.Plant(tree.Root, record);
        }

        _games.Add((tree, TreeSnapshot.Of(tree.Root)));
        return tree.Root;
    }

    /// <summary>Checks every game folder holds what it held when made.</summary>
    public void AssertUnchanged()
    {
        foreach ((GameTree tree, TreeSnapshot before) in _games)
        {
            before.AssertSame(TreeSnapshot.Of(tree.Root));
        }
    }

    /// <summary>The games in <paramref name="folders"/> checked together, each as its facts read it.</summary>
    public Task<IReadOnlyList<GameVersions>> CheckAsync(IEnumerable<(string Folder, RouteFacts Facts)> folders) =>
        new VersionCheck(Recorded.Reader(), Sources.Components.Run, Log)
            .CheckAsync([.. folders.Select(game => new VersionCheckRequest(game.Folder, game.Facts))], Sources.Components.Cancellation);

    /// <summary>The games in <paramref name="folders"/> checked together, each as the RTX 5070 game.</summary>
    public Task<IReadOnlyList<GameVersions>> CheckAsync(params string[] folders) => CheckAsync(folders.Select(folder => (folder, GatherFiles.Rtx50Game)));

    /// <summary>The game in <paramref name="folder"/> checked alone, as the RTX 5070 game.</summary>
    public async Task<GameVersions> CheckOneAsync(string folder) => (await CheckAsync(folder))[0];

    public void Dispose()
    {
        Sources.Dispose();
        foreach ((GameTree tree, _) in _games)
        {
            tree.Dispose();
        }
    }
}

/// <summary>The records, games and readings a version check test uses.</summary>
internal static class VersionRecords
{
    /// <summary>The RTX 5070 game on driver 616.64, from which <c>renodx-dlss5</c> is pinned to 4.55.</summary>
    public static RouteFacts DriverFault =>
        GatherFiles.Rtx50Game with { Gpu = GpuFacts.From(new GpuReading([new(0x10DE, "NVIDIA GeForce RTX 5070", false)], "32.0.16.1664", [])) };

    /// <summary>The RTX 5070 game on OpenGL, where <c>renodx-dlss5</c> is pinned to 4.60.</summary>
    public static RouteFacts OpenGl => GatherFiles.Rtx50Game with { Api = GraphicsApi.OpenGL };

    /// <summary>An installed record of <paramref name="route"/> with <paramref name="choices"/> (the defaults when null), listing <paramref name="components"/>.</summary>
    public static InstallRecord Record(RouteId route, RouteSettings? choices, params (string Id, string Label)[] components) =>
        Recorded.Install() with
        {
            Route = route,
            Choices = choices ?? RouteSettings.Default,
            Components = components.ToDictionary(component => component.Id, component => component.Label, StringComparer.Ordinal),
        };

    /// <summary>Each component as <c>id recorded -&gt; current standing</c>, joined by <c> | </c>.</summary>
    public static string Describe(GameVersions game) =>
        string.Join(" | ", game.Components.Select(component => $"{component.Id} {component.Recorded} -> {component.Current ?? "-"} {component.Standing}"));

    /// <summary>Each files line as its text and the names in brackets, joined by <c> | </c>.</summary>
    public static string DescribeFiles(GameVersions game) =>
        string.Join(" | ", game.Files.Select(line => $"{line.Text} [{string.Join(", ", line.Names)}]"));

    /// <summary>Each game's summary, joined by <c> | </c>.</summary>
    public static string Summaries(IEnumerable<GameVersions> games) => string.Join(" | ", games.Select(game => game.Summary));

    /// <summary>Each game's outcome, joined by <c>, </c>.</summary>
    public static string Outcomes(IEnumerable<GameVersions> games) => string.Join(", ", games.Select(game => game.Outcome));
}

/// <summary>The sources a version check test serves besides the gather's.</summary>
internal static class VersionSources
{
    /// <summary>The feeder's 15 newest releases are all test builds, the newest <c>v1.16.0-beta.6</c>; its pages and its latest release out of reach.</summary>
    public static GatherBed OnlyFeederBetas(this GatherBed bed)
    {
        _ = bed.Components.Json(ComponentsBed.ApiList(FeederFixtures.Repo, 15), FeederFixtures.OnlyBetas())
            .Unreachable(ComponentsBed.ListPage(FeederFixtures.Repo, 1));
        bed.Components.Server.Answer(ComponentsBed.Api(FeederFixtures.Repo, "/latest"), System.Net.HttpStatusCode.NotFound, "{}");
        return bed;
    }
}
