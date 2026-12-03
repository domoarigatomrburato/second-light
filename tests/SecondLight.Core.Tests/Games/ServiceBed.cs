using Microsoft.Extensions.Time.Testing;
using SecondLight.Core.Games;
using SecondLight.Core.Platform;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.Library.Scanning;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// The service as a process builds it, over fakes of Windows: a game folder whose executable imports Direct3D 12, the tool's
/// data folder, Windows' own folder, registries in memory, an RTX 4070, and the components served by a gather bed, built on
/// the first request so a test that only reads builds none. The job lock is the bed's own, so no other test holds it.
/// </summary>
internal sealed class ServiceBed : IDisposable
{
    private readonly GameTree _system = new("System32");
    private readonly GameTree? _game;
    private readonly GameTree? _data;
    private readonly Lazy<GatherBed> _gather;
    private readonly FirstRequestServer _server;
    private readonly List<GameService> _services = [];

    /// <param name="context">The test's.</param>
    /// <param name="files">What the game folder holds; <c>Game.exe</c> importing Direct3D 12 when they name no <c>Game.exe</c> anywhere.</param>
    public ServiceBed(TestContext context, params IEnumerable<TreeFile> files)
        : this(context, Tree([.. files]), new GameTree("second-light"))
    {
    }

    /// <summary>The bed over another game folder, <paramref name="game"/>, with the tool's data in <paramref name="data"/>, both the test's.</summary>
    public ServiceBed(TestContext context, string game, string data)
        : this(context, null, null, game, data)
    {
    }

    private ServiceBed(TestContext context, GameTree game, GameTree data)
        : this(context, game, data, game.Root, data.Root)
    {
    }

    private ServiceBed(TestContext context, GameTree? game, GameTree? data, string root, string dataFolder)
    {
        _game = game;
        _data = data;
        _gather = new(() => RouteInstallBeds.Everything(context));
        _server = new(_gather);
        Root = root;
        FakeTimeProvider time = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
        Host = Fakes.Host(time, new FakeChoices(time), _ => _server, dataFolder, _system.Root);
    }

    /// <summary>A bed whose game folder holds no executable: a readme alone.</summary>
    public static ServiceBed WithoutExecutable(TestContext context)
    {
        ServiceBed bed = new(context, TreeFile.Text("readme.txt", "no executable here"));
        File.Delete(Path.Join(bed.Root, "Game.exe"));
        return bed;
    }

    /// <summary>The game folder the service reads.</summary>
    public string Root { get; }

    /// <summary>The components the jobs fetch, served from the first request on.</summary>
    public GatherBed Gather => _gather.Value;

    public ServiceHost Host { get; }

    /// <summary>Windows, as the service reads and changes it.</summary>
    public ServiceFakes Fakes { get; } = new();

    /// <summary>The job lock's name, the bed's own.</summary>
    public string LockName { get; } = @"Local\second-light-test-job-" + Guid.NewGuid().ToString("N");

    /// <summary>A 64-bit executable importing <paramref name="imports"/>.</summary>
    public static byte[] Executable(params string[] imports) => new TestPe().WithImports(imports).ToBytes();

    /// <summary>A new service over the bed, disposed with it; told of waits through <paramref name="waiting"/>.</summary>
    public GameService Service(IProgress<JobWaiting>? waiting = null) => ServiceOver(Host, waiting);

    /// <summary>A new service over the bed, disposed with it, its requests sent through <paramref name="http"/> instead of the bed's server.</summary>
    public GameService ServiceThrough(HttpMessageHandler http, IProgress<JobWaiting>? waiting = null) => ServiceOver(Host with { Http = _ => http }, waiting);

    /// <summary>
    /// A new service over <paramref name="host"/>, a composition root's, holding the bed's job lock, opened through
    /// <paramref name="openLock"/> when given; disposed with the bed.
    /// </summary>
    public GameService ServiceOver(ServiceHost host, IProgress<JobWaiting>? waiting, Func<string, Mutex>? openLock = null) =>
        Kept(new(host with { Net = TestBed.SingleAttempt }, LockName, openLock ?? NamedMutex.Open) { Waiting = waiting });

    /// <summary>A new service over the bed, disposed with it, its job lock opened through <paramref name="openLock"/>.</summary>
    public GameService ServiceOpening(Func<string, Mutex> openLock) => Kept(new(Host with { Net = TestBed.SingleAttempt }, LockName, openLock));

    /// <summary>The game folder as it is now.</summary>
    public TreeSnapshot Folder() => TreeSnapshot.Of(Root);

    /// <summary>The game as the service reads its folder, through a new service.</summary>
    public Task<GameView> ReadAsync(CancellationToken cancellationToken) => Service().ReadFolderAsync(Root, cancellationToken);

    /// <summary>The job lock as another process holds it, doing <paramref name="doing"/>.</summary>
    public Task<IAsyncDisposable> HoldAsync(string doing, CancellationToken cancellationToken) =>
        new JobLock(LockName, Path.Join(Host.DataFolder, JobLock.NoteName), NamedMutex.Open).TakeAsync(doing, null, cancellationToken);

    public void Dispose()
    {
        foreach (GameService service in _services)
        {
            service.Dispose();
        }

        _server.Dispose();
        if (_gather.IsValueCreated)
        {
            _gather.Value.Dispose();
        }

        _game?.Dispose();
        _data?.Dispose();
        _system.Dispose();
    }

    // service, disposed with the bed.
    private GameService Kept(GameService service)
    {
        _services.Add(service);
        return service;
    }

    // The game folder holding files, with Game.exe importing Direct3D 12 when they name none anywhere.
    private static GameTree Tree(TreeFile[] files) =>
        GameTree.Of(files.Any(file => file.Path.EndsWith("Game.exe", StringComparison.Ordinal)) ? files : [TreeFile.Bytes("Game.exe", Executable("d3d12.dll")), .. files]);

    // The gather bed's server, the bed built on the first request.
    private sealed class FirstRequestServer(Lazy<GatherBed> gather) : DelegatingHandler
    {
        private readonly Lock _first = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_first)
            {
                InnerHandler ??= gather.Value.Components.Server;
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
