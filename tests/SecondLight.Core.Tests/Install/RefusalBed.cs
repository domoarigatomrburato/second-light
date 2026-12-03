using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Library;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A transaction bed with what the first phase of an install asks besides: the folder's access, the running
/// processes, the drive's room, and a request for a game read as a 64-bit Direct3D 12 <c>Game.exe</c>.
/// </summary>
internal sealed class RefusalBed : IDisposable
{
    public RefusalBed(params IEnumerable<TreeFile> files) => Bed = new(files);

    // A copy of source's folders and drives, with processes and access of its own.
    private RefusalBed(RefusalBed source)
    {
        Bed = source.Bed.Clone();
        Drive = source.Drive;
        OtherDrives = source.OtherDrives;
    }

    public TransactionBed Bed { get; }

    public GameTree Tree => Bed.Tree;

    public FakeFolderAccess Access { get; } = new();

    public FakeProcesses Processes { get; } = new();

    /// <summary>The game's drive; a terabyte free unless the test says otherwise.</summary>
    public DriveSpace Drive { get; set; } = new("G:", 1L << 40);

    /// <summary>Drives other than the game's, each for the paths below its folder.</summary>
    public (string Folder, DriveSpace Drive)[] OtherDrives { get; set; } = [];

    /// <summary>The drives' room as the checks read it: <see cref="OtherDrives"/>, then the game's.</summary>
    public FakeFreeSpace Space => new([.. OtherDrives, ("", Drive)]);

    /// <summary>The first phase over the bed, with its registries and layer folder when it has them.</summary>
    public InstallRefusals Refusals() =>
        new(Access, Processes, Space, NullLogger.Instance) { Shared = Bed.Shared };

    /// <summary>The game as the library read it: <c>Game.exe</c> in the game folder, 64-bit, Direct3D 12.</summary>
    public GameEntry Game => new()
    {
        Name = "Game",
        Folder = Tree.Root,
        Source = GameSource.Steam,
        Executable = Tree.PathOf("Game.exe"),
        Candidates = [Tree.PathOf("Game.exe")],
        Bitness = Bitness.Bits64,
        Api = GraphicsApi.DX12,
    };

    /// <summary>Windows' own folder as the survey reads it: none here, so the game's compiler is never compared.</summary>
    public string SystemFolder => Path.Join(Bed.DataRoot, "System32");

    /// <summary>The first phase's check of <paramref name="request"/>, over the record its install folder holds now.</summary>
    public async Task<InstallCheck> CheckAsync(RefusalRequest request, CancellationToken cancellationToken) =>
        await Refusals().CheckAsync(request, await RecordedAsync(request.InstallFolder, cancellationToken), cancellationToken);

    /// <summary>The first phase's check of <paramref name="request"/>, built over the folder as it is now.</summary>
    public async Task<InstallCheck> CheckAsync(BedRequest request, CancellationToken cancellationToken) =>
        await CheckAsync(await RequestAsync(request, cancellationToken), cancellationToken);

    /// <summary>The check after the gather of <paramref name="request"/> over <paramref name="gathered"/>, over the record its install folder holds now.</summary>
    public async Task<InstallCheck> CheckGatheredAsync(RefusalRequest request, PlanFiles gathered, CancellationToken cancellationToken) =>
        await Refusals().CheckGatheredAsync(request, await RecordedAsync(request.InstallFolder, cancellationToken), gathered, cancellationToken);

    /// <summary>The check after the gather of <paramref name="request"/> over <paramref name="gathered"/>, built over the folder as it is now.</summary>
    public async Task<InstallCheck> CheckGatheredAsync(BedRequest request, PlanFiles gathered, CancellationToken cancellationToken) =>
        await CheckGatheredAsync(await RequestAsync(request, cancellationToken), gathered, cancellationToken);

    /// <summary>
    /// The checks' request for <paramref name="request"/>, built as the install builds it, through <see cref="RouteInstallRequest"/>:
    /// the settings as the route reads them, and the request's game folder surveyed over the record its install folder holds now.
    /// </summary>
    public async Task<RefusalRequest> RequestAsync(BedRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        RouteInstallRequest install = request.Install();
        RecordedInstall? recorded = await RecordedAsync(install.InstallFolder, cancellationToken);
        FolderSurvey survey = await FolderSurvey.ReadAsync(install.Survey(recorded, SystemFolder), cancellationToken);
        return install.Refusal(request.Plan, survey, request.Agility);
    }

    /// <summary>A bed holding a copy of this one's game folder and data folder, on the same drives: one install, many runs.</summary>
    public RefusalBed Clone() => new(this);

    public void Dispose() => Bed.Dispose();

    // The record the install folder holds now, as the survey would read it.
    private Task<RecordedInstall?> RecordedAsync(string installFolder, CancellationToken cancellationToken) =>
        Bed.Records().FindAsync(installFolder, cancellationToken);
}

/// <summary>
/// What a test asks a refusal bed to check: a plan, and the game, the offer, the facts and the settings an install request names.
/// The bed builds the checks' request from it as the install does (<see cref="RefusalBed.RequestAsync"/>).
/// </summary>
/// <param name="Plan">The plan checked.</param>
/// <param name="Game">The game, as the library read it.</param>
internal sealed record BedRequest(InstallPlan Plan, GameEntry Game)
{
    public RouteChoice Offer { get; init; } = RefusalGames.Offer(Plan.Header.Replay!.Route);

    public RouteFacts Facts { get; init; } = RefusalGames.Facts;

    public RouteSettings Settings { get; init; } = RouteSettings.Default;

    public bool IgnoreGpuMismatch { get; init; }

    public bool OffersInstallAnyway { get; init; } = true;

    public string? OwnFrameGenerationStore { get; init; }

    public AgilityUnmet? Agility { get; init; }

    /// <summary>The install request it names.</summary>
    public RouteInstallRequest Install() => new()
    {
        Game = Game,
        Offer = Offer,
        Route = Plan.Header.Replay!.Route,
        Facts = Facts,
        Settings = Settings,
        ToolVersion = "1.0.0-test",
        IgnoreGpuMismatch = IgnoreGpuMismatch,
        OffersInstallAnyway = OffersInstallAnyway,
        OwnFrameGenerationStore = OwnFrameGenerationStore,
    };
}

/// <summary>The game and the route as a request names them.</summary>
internal static class RefusalGames
{
    /// <summary>The game as the routes read it: <c>Game.exe</c>, Direct3D 12, 64-bit, nothing shipped of its own, the card not read.</summary>
    public static RouteFacts Facts => RouteFactsBeds.Game(executable: "Game.exe");

    public static RouteOption Option(RouteId route, RouteReliability reliability = RouteReliability.Stable) => new(route, true, [], reliability, []);

    /// <summary>A dropdown offering <paramref name="options"/>.</summary>
    public static RouteChoice Offer(params RouteOption[] options) => new() { Options = options, Reason = new("RouteFitNative", []) };

    /// <summary>A dropdown offering <paramref name="route"/> alone, usable and <paramref name="reliability"/>.</summary>
    public static RouteChoice Offer(RouteId route, RouteReliability reliability = RouteReliability.Stable) => Offer(Option(route, reliability));
}

/// <summary>What a test does to a refusal bed besides checking.</summary>
internal static class RefusalBedRuns
{
    /// <summary>Why a job on the bed's game cannot go ahead while a program from its folder runs, as each job asks it.</summary>
    public static InstallBlocker? Running(this RefusalBed bed) => FolderRefusals.GameRunning(bed.Processes, bed.Tree.Root, bed.Tree.Root);

    /// <summary>A request to install <paramref name="plan"/>'s route, stable and without warnings, with <paramref name="settings"/>; the card not read.</summary>
    public static BedRequest Request(this RefusalBed bed, InstallPlan plan, RouteSettings? settings = null) =>
        new(plan, bed.Game) { Settings = settings ?? RouteSettings.Default };

    /// <summary>A request for <paramref name="route"/> placing one add-on (or <paramref name="placed"/>) in the game folder, with <paramref name="settings"/>.</summary>
    public static BedRequest Request(this RefusalBed bed, RouteId route, RouteSettings? settings = null, string placed = "some.addon64") =>
        bed.Request(bed.Bed.Plan(route, PlanBeds.Place(placed, GameFolders.Dll("ours"))), settings);

    /// <summary>Holds <paramref name="relative"/> open for reading, as a launcher holds the proxy DLL, until disposed.</summary>
    public static FileStream Hold(this RefusalBed bed, string relative) => new(bed.Tree.PathOf(relative), FileMode.Open, FileAccess.Read, FileShare.Read);

    /// <summary>Holds <paramref name="relative"/> open with no sharing, so no other reader can open it, until disposed.</summary>
    public static FileStream Lock(this RefusalBed bed, string relative) => new(bed.Tree.PathOf(relative), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    /// <summary>The preview of <paramref name="request"/>'s install.</summary>
    public static async Task<InstallPreview> PreviewAsync(this RefusalBed bed, BedRequest request, CancellationToken cancellationToken) =>
        InstallPreview.Of(await bed.CheckAsync(request, cancellationToken));
}

/// <summary>What a test reads out of a check.</summary>
internal static class CheckReads
{
    /// <summary>The blockers, in order, as <c>kind: text</c> lines; empty when none.</summary>
    public static string Lines(this InstallCheck check) => string.Join("\n", check.Blockers.Select(blocker => $"{blocker.Kind}: {blocker.Text}"));

    /// <summary>The kinds of the blockers, in order, joined by <c>, </c>.</summary>
    public static string Kinds(this InstallCheck check) => string.Join(", ", check.Blockers.Select(blocker => blocker.Kind));

    /// <summary>The text of the one blocker of <paramref name="kind"/>, which the test expects.</summary>
    public static string Only(this InstallCheck check, BlockerKind kind) =>
        check.Blockers.SingleOrDefault(blocker => blocker.Kind == kind)?.Text ?? throw new AssertFailedException($"no {kind} blocker: {check.Kinds()}");

    /// <summary>Checks the one blocker of <paramref name="kind"/> says <paramref name="part"/>.</summary>
    public static void AssertSays(this InstallCheck check, BlockerKind kind, string part)
    {
        string text = check.Only(kind);
        Assert.IsTrue(text.Contains(part, StringComparison.Ordinal), $"the {kind} blocker says: {text}");
    }

    /// <summary>Checks nothing stops the install.</summary>
    public static void AssertAllowed(this InstallCheck check) => Assert.IsTrue(check.CanInstall, check.Kinds());
}
