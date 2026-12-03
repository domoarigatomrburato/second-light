using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
using SecondLight.Core.Library;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// A library of some of the spec's fixture games (dlss-updates.md, "Fixtures"), each in its own folder of one update bed: Alpha behind,
/// Bravo current, Charlie with an anti-cheat, Delta running, Echo 32-bit, Golf behind in two copies, Hotel whose DLSS 5 install
/// swapped its only runtime, Lima whose second runtime is refused, and Kilo behind but kept.
/// </summary>
internal sealed class LibraryBed : IDisposable
{
    /// <summary>Every game, in the library's order.</summary>
    public static readonly string[] Names = ["Alpha", "Bravo", "Charlie", "Delta", "Echo", "Golf", "Hotel", "Lima", "Kilo"];

    private readonly string[] _names;
    private IDisposable? _limaDenied;

    private LibraryBed(UpdateBed bed, string[] names)
    {
        Bed = bed;
        _names = names;
    }

    public UpdateBed Bed { get; }

    private CancellationToken Ct => Bed.Context.CancellationToken;

    /// <summary>
    /// The library of the games named (every game when none), each as the fixtures set it up: Delta's game running, Hotel's DLSS 5
    /// install made, Kilo kept and Lima's second runtime's folder refusing changes.
    /// </summary>
    public static async Task<LibraryBed> NewAsync(TestContext context, params string[] names)
    {
        string[] built = names.Length == 0 ? Names : names;
        LibraryBed library = new(new(context, LibraryGames.Files(built)), built);
        await library.SetUpAsync();
        return library;
    }

    // Each game named as the fixtures set it up.
    private async Task SetUpAsync()
    {
        if (_names.Contains("Delta"))
        {
            Start("Delta");
        }

        if (_names.Contains("Hotel"))
        {
            await UpdateStacks.InstallBridgeAsync(Bed, Bed.PathOf("Hotel"), keepGameDlss: false, Ct);
        }

        if (_names.Contains("Kilo"))
        {
            await Bed.KeepAsync(kept: true, await GameAsync("Kilo"));
        }

        if (_names.Contains("Lima"))
        {
            _limaDenied = Access.DenyChanges(Bed.PathOf("Lima/B"));
        }
    }

    /// <summary>The game named, as read now.</summary>
    public Task<GameEntry> GameAsync(string name) => Bed.GameAsync(Bed.PathOf(name));

    /// <summary>The games named (every game of the library when none), as one service reads them now.</summary>
    public async Task<IReadOnlyList<GameEntry>> GamesAsync(params string[] names)
    {
        GameService service = Bed.NewService();
        List<GameEntry> games = [];
        foreach (string name in names.Length == 0 ? _names : names)
        {
            games.Add((await service.ReadFolderAsync(Bed.PathOf(name), Ct)).Entry);
        }

        return games;
    }

    /// <summary>The names of the games update all would take among <paramref name="games"/> against <paramref name="newest"/>.</summary>
    public async Task<string> TakesAsync(IReadOnlyList<GameEntry> games, RuntimeStamps? newest) =>
        Passes.Named(await Bed.NewService().Dlss.UpdateAllTakesAsync(games, newest, Ct));

    /// <summary>The names of the games update all would take among <paramref name="names"/> (every game of the library when none), NVIDIA's newest asked first.</summary>
    public async Task<string> TakesAsync(params string[] names) => await TakesAsync(await GamesAsync(names), await Bed.NewestAsync());

    /// <summary>Update all over the games named (every game of the library when none), told to <paramref name="progress"/>, on a service told of waits through <paramref name="waiting"/>.</summary>
    public async Task<DlssUpdateAllOutcome> UpdateAllAsync(string[] names, IProgress<DlssUpdateAllProgress>? progress = null, IProgress<JobWaiting>? waiting = null, CancellationToken? cancellation = null) =>
        await Bed.NewService(jobWaiting: waiting).Dlss.UpdateAllAsync(await GamesAsync(names), progress, cancellation ?? Ct);


    /// <summary>Starts the game named, as the person would.</summary>
    public void Start(string game) => _ = Bed.Service.Fakes.Processes.Run(Bed.PathOf(game + "/Game.exe"));

    /// <summary>How many times the process list was taken.</summary>
    public int Listings => Bed.Service.Fakes.Processes.Listings;

    /// <summary>The version of the file at <paramref name="path"/> in the library.</summary>
    public async Task<string?> VersionAsync(string path) => await Bed.VersionAsync(path);

    /// <summary>The game's folder as it is now.</summary>
    public TreeSnapshot Folder(string name) => TreeSnapshot.Of(Bed.PathOf(name));

    /// <summary>Every game's folder of the library as it is now.</summary>
    public IReadOnlyDictionary<string, TreeSnapshot> Folders() => _names.ToDictionary(name => name, Folder);

    /// <summary>Asserts that every game's folder but <paramref name="changed"/>'s is as <paramref name="before"/> holds it.</summary>
    public void AssertUnchanged(IReadOnlyDictionary<string, TreeSnapshot> before, params string[] changed)
    {
        foreach (string name in _names.Except(changed))
        {
            before[name].AssertSame(Folder(name));
        }
    }

    public void Dispose()
    {
        _limaDenied?.Dispose();
        Bed.Dispose();
    }
}

/// <summary>The runs on a library a test expects to end a certain way.</summary>
internal static class LibraryRuns
{
    /// <summary>Makes checking whether the game's folder can be written fail, as when Windows refuses to read its access list.</summary>
    public static void AccessFails(this LibraryBed library, string game) => _ = library.Bed.Service.Fakes.Access.Fail(library.Bed.PathOf(game));

    /// <summary>The game named updated alone, by hand, with nothing allowed.</summary>
    public static async Task<DlssUpdateOutcome> UpdateOneAsync(this LibraryBed library, string name) =>
        await library.Bed.UpdateAsync(new() { Game = await library.GameAsync(name) });

    /// <summary>
    /// The names of the games update all would take among every game, counted while another job holds the job lock, NVIDIA's
    /// newest and the games read first; and whether the count wrote anything into the games' folders or the tool's data.
    /// </summary>
    public static async Task<(string Taken, string? Written)> CountWhileLockedAsync(this LibraryBed library)
    {
        RuntimeStamps? newest = await library.Bed.NewestAsync();
        IReadOnlyList<GameEntry> games = await library.GamesAsync();
        using IDisposable held = await library.Bed.Service.HoldAsync("install on Other", library.Bed.Context.CancellationToken);
        var folders = TreeSnapshot.Of(library.Bed.Root);
        var data = TreeSnapshot.Of(library.Bed.Service.Host.DataFolder);
        string taken = await library.TakesAsync(games, newest);
        return (taken, folders.Difference(TreeSnapshot.Of(library.Bed.Root)) ?? data.Difference(TreeSnapshot.Of(library.Bed.Service.Host.DataFolder)));
    }

    /// <summary>Update all over the games named, the job lock refused once <paramref name="game"/>'s turn has ended; the stop it throws, which the test expects.</summary>
    public static async Task<DlssUpdateAllStoppedException> LockRefusedAfterAsync(this LibraryBed library, string[] names, string game) =>
        await Assert.ThrowsAsync<DlssUpdateAllStoppedException>(() => library.UpdateAllAsync(names, Passes.AfterTurn(game, () => library.Bed.Lock.Refused = true)));

    /// <summary>
    /// Update all over the games named, cancelled through the source <paramref name="progress"/> is given; the cancellation it
    /// throws, which the test expects.
    /// </summary>
    public static async Task<DlssUpdateAllCancelledException> CancelledAsync(this LibraryBed library, string[] names, Func<CancellationTokenSource, IProgress<DlssUpdateAllProgress>> progress)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(library.Bed.Context.CancellationToken);
        return await Assert.ThrowsAsync<DlssUpdateAllCancelledException>(() => library.UpdateAllAsync(names, progress(cancel), cancellation: cancel.Token));
    }
}

/// <summary>The library's games, each in its own folder.</summary>
internal static class LibraryGames
{
    /// <summary>The files of the games named.</summary>
    public static TreeFile[] Files(IReadOnlyCollection<string> names) => [.. All().Where(file => names.Contains(file.Path.Split('/')[0]))];

    // Every game's files.
    private static TreeFile[] All() =>
    [
        .. Game("Alpha", UpdateGameTests.Alpha),
        .. Game("Bravo", At(Dlss, "310.9.1")),
        .. Game("Charlie", At(Dlss, "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac")),
        .. Game("Delta", At(Dlss, "3.7.20")),
        Game32 with { Path = "Echo/Game.exe" },
        At("Echo/" + Dlss, "3.7.20"),
        .. Game("Golf", At("Engine/Binaries/Win64/nvngx_dlss.dll", "3.7.20"), At("Storage/nvngx_dlss.dll", "3.7.20")),
        .. Game("Hotel", At(Dlss, "3.7.20")),
        .. Game("Lima", At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlssg.dll", "3.5.0")),
        .. Game("Kilo", At(Dlss, "3.7.20")),
    ];

    // A 64-bit Direct3D 12 game in the folder name, holding files.
    private static IEnumerable<TreeFile> Game(string name, params TreeFile[] files) =>
        [TreeFile.Bytes($"{name}/Game.exe", ServiceBed.Executable("d3d12.dll")), .. files.Select(file => file with { Path = $"{name}/{file.Path}" })];
}
