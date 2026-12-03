using SecondLight.Core.Games;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// A game whose DLSS runtimes the games service updates and restores: a service bed over the game's files, NVIDIA's tag redirect
/// and its three runtimes served apart from the components the route installs fetch, and a signature check the test can turn
/// against NVIDIA's files. Every job runs through a new service, as a process builds it.
/// </summary>
internal sealed class UpdateBed : IDisposable
{
    /// <summary>The tag NVIDIA's redirect names.</summary>
    public const string Tag = "v310.9.1";

    /// <summary>The versions stamped in NVIDIA's runtimes at <see cref="Tag"/>, each lower than the tag, as NVIDIA numbers them.</summary>
    public const string NewDlss = "310.4.0";

    public const string NewDlssg = "310.5.2";

    public const string NewDlssd = "310.3.0";

    /// <summary>Super resolution's runtime, as a game ships it.</summary>
    public const string Dlss = KnownFiles.Dlss;

    /// <param name="context">The test's.</param>
    /// <param name="files">What the game folder holds; <c>Game.exe</c> importing Direct3D 12 when they name none.</param>
    public UpdateBed(TestContext context, params IEnumerable<TreeFile> files)
    {
        Context = context;
        Service = new(context, files);
        Nvidia = new NvidiaPublisher(Service.Host.Time).Published(Tag, NewDlss, NewDlssg, NewDlssd);
    }

    public TestContext Context { get; }

    public ServiceBed Service { get; }

    /// <summary>NVIDIA's servers: the tag redirect and the raw runtimes.</summary>
    public NvidiaPublisher Nvidia { get; }

    /// <summary>The signature check, NVIDIA's on every file unless the test answers otherwise.</summary>
    public FakeSigner Signatures { get; } = new();

    /// <summary>The game folder.</summary>
    public string Root => Service.Root;

    /// <summary>A 64-bit runtime stamped <paramref name="version"/>.</summary>
    public static byte[] Dll(string version) => new TestPe(TestPe.Amd64).WithVersion(new VersionBlock(version + ".0")).ToBytes();

    /// <summary>NVIDIA's published runtime stamped <paramref name="version"/>: just large enough to be one.</summary>
    public static byte[] Runtime(string version, ushort machine = TestPe.Amd64) => NvidiaServing.Runtime(version + ".0", machine);

    /// <summary>A file of the game: a runtime stamped <paramref name="version"/> at <paramref name="path"/>.</summary>
    public static TreeFile At(string path, string version) => TreeFile.Bytes(path, Dll(version));

    /// <summary>A 32-bit <c>Game.exe</c> importing Direct3D 9.</summary>
    public static TreeFile Game32 => TreeFile.Bytes("Game.exe", new TestPe(TestPe.I386).WithImports("d3d9.dll").ToBytes());

    /// <summary>A 64-bit runtime with no version resource.</summary>
    public static TreeFile Unversioned(string path) => TreeFile.Bytes(path, new TestPe(TestPe.Amd64).ToBytes());

    /// <summary>
    /// A new service over the bed, NVIDIA's requests to its servers, the rest to the components' bed; the folder access or drives the
    /// ones given, its job lock opened through <see cref="Lock"/>. Its clock fires a held file's short retry waits at once, so a refused change does not wait on the bed's still clock.
    /// </summary>
    public GameService NewService(IFolderAccess? access = null, IFreeSpace? space = null, IProgress<JobWaiting>? jobWaiting = null) =>
        Service.ServiceOver(Service.Host with { Time = new RetriesAtOnce(Service.Host.Time, () => Waiting?.Invoke()), Http = Nvidia.Apart(Service), Signatures = Signatures, Access = access ?? Service.Host.Access, Space = space ?? Service.Host.Space }, jobWaiting, Lock.Open);

    /// <summary>The job lock of the bed's new services, which a test can refuse.</summary>
    public RefusableLock Lock { get; } = new();

    /// <summary>Called as a job starts to wait for a held file: the tests' point to press Ctrl+C inside a transaction.</summary>
    public Action? Waiting { get; set; }

    /// <summary>The game folder as it is now.</summary>
    public TreeSnapshot Folder() => Service.Folder();

    /// <summary>The full path of <paramref name="path"/> in the game folder.</summary>
    public string PathOf(string path) => Path.Join(Root, path);

    /// <summary>Deletes the download cache's files, as if the person cleared it: the kept stamps stay.</summary>
    public void ClearDownloads() => Directory.Delete(Path.Join(Service.Host.DataFolder, "cache", "files"), recursive: true);

    public void Dispose() => Service.Dispose();

    /// <summary>
    /// The bed's still clock, but for the short waits between the tries of a change another program holds, which fire at once:
    /// the network's timeouts never fire, and a refused change gives up without waiting.
    /// </summary>
    private sealed class RetriesAtOnce(TimeProvider still, Action waiting) : TimeProvider
    {
        private static readonly TimeSpan _retryWait = TimeSpan.FromSeconds(1);
        private readonly RecordingTimers _atOnce = new();

        public override DateTimeOffset GetUtcNow() => still.GetUtcNow();

        public override long GetTimestamp() => still.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime > TimeSpan.Zero && dueTime <= _retryWait)
            {
                waiting();
                return _atOnce.CreateTimer(callback, state, dueTime, period);
            }

            return still.CreateTimer(callback, state, dueTime, period);
        }
    }
}
