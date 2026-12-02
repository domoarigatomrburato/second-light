using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Games;
using SecondLight.Core.Net;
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

    /// <summary>The signature check, NVIDIA's on every file unless the test turns it.</summary>
    public SwitchedSigner Signatures { get; } = new();

    /// <summary>The game folder.</summary>
    public string Root => Service.Root;

    /// <summary>A 64-bit runtime stamped <paramref name="version"/>.</summary>
    public static byte[] Dll(string version) => new TestPe(TestPe.Amd64).WithVersion(new VersionBlock(version + ".0")).ToBytes();

    /// <summary>NVIDIA's published runtime stamped <paramref name="version"/>: just large enough to be one.</summary>
    public static byte[] Runtime(string version, ushort machine = TestPe.Amd64) => new TestPe(machine) { Size = NvidiaFiles.MinRawSize }.WithVersion(new VersionBlock(version + ".0")).ToBytes();

    /// <summary>A file of the game: a runtime stamped <paramref name="version"/> at <paramref name="path"/>.</summary>
    public static TreeFile At(string path, string version) => TreeFile.Bytes(path, Dll(version));

    /// <summary>A 32-bit <c>Game.exe</c> importing Direct3D 9.</summary>
    public static TreeFile Game32 => TreeFile.Bytes("Game.exe", new TestPe(TestPe.I386).WithImports("d3d9.dll").ToBytes());

    /// <summary>A 64-bit runtime with no version resource.</summary>
    public static TreeFile Unversioned(string path) => TreeFile.Bytes(path, new TestPe(TestPe.Amd64).ToBytes());

    /// <summary>
    /// A new service over the bed, NVIDIA's requests to its servers, the rest to the components' bed; the folder access or drives the
    /// ones given. Its clock fires a held file's short retry waits at once, so a refused change does not wait on the bed's still clock.
    /// </summary>
    public GameService NewService(IFolderAccess? access = null, IFreeSpace? space = null) =>
        Service.ServiceOver(Service.Host with { Time = new RetriesAtOnce(Service.Host.Time), Http = Nvidia.Apart(Service), Signatures = Signatures, Access = access ?? Service.Host.Access, Space = space ?? Service.Host.Space }, null);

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
    private sealed class RetriesAtOnce(TimeProvider still) : TimeProvider
    {
        private static readonly TimeSpan _retryWait = TimeSpan.FromSeconds(1);
        private readonly RecordingTimers _atOnce = new();

        public override DateTimeOffset GetUtcNow() => still.GetUtcNow();

        public override long GetTimestamp() => still.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            dueTime > TimeSpan.Zero && dueTime <= _retryWait ? _atOnce.CreateTimer(callback, state, dueTime, period) : still.CreateTimer(callback, state, dueTime, period);
    }

    /// <summary>NVIDIA's signature on every file unless the test refuses them all.</summary>
    internal sealed class SwitchedSigner : ISignatureVerifier
    {
        /// <summary>Whether every file is refused as unsigned.</summary>
        public bool Unsigned { get; set; }

        public Task<SignatureCheck> CheckAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(Unsigned ? FakeSigner.Unsigned : FakeSigner.SignedBy(FakeSigner.Nvidia));
    }
}
