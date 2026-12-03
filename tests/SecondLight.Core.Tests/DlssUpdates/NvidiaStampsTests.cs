using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Graphics;
using SecondLight.Core.Net;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>NVIDIA's newest runtimes by the versions stamped in its published files, kept by tag.</summary>
[TestClass]
public sealed class NvidiaStampsTests(TestContext testContext)
{
    // What StampsBed.Usual serves, as StampsFixtures.Text reads it.
    private const string Usual = "v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, FrameGeneration 310.5.2, RayReconstruction 310.3.0";

    [TestMethod]
    public async Task Each_family_has_the_version_stamped_in_NVIDIAs_file_at_the_tag()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual(Usual, StampsFixtures.Text(newest.Newest));
        Assert.IsNull(newest.Earlier);
    }

    [TestMethod]
    public async Task The_files_are_taken_at_the_tag_the_redirect_named()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Tag("v310.9.16").Serve("v310.9.16", "310.9.16.0", "310.9.16.0", "310.9.16.0");

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("310.9.16 (NVIDIA SDK)", newest.Newest!.Label);
        Assert.AreEqual("310.9.16", newest.Newest.VersionOf(RuntimeFamily.RayReconstruction));
        Assert.AreEqual(1, bed.Server.RequestsTo(GatherFiles.NvidiaRaw(KnownFiles.RayReconstruction, "v310.9.16")));
    }

    [TestMethod]
    public async Task A_later_check_of_the_same_tag_downloads_nothing()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = await bed.Check();
        Directory.Delete(Path.Join(bed.Net.CacheRoot, "files"), recursive: true);

        NewestRuntimes again = await bed.Check();

        Assert.AreEqual(Usual, StampsFixtures.Text(again.Newest));
        Assert.AreEqual(3, bed.RawRequests("v310.9.1"), "each file was downloaded by the first check only");
    }

    [TestMethod]
    public async Task One_run_checks_once_and_answers_the_same_newest_every_time()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        NvidiaStamps stamps = bed.Stamps();
        NewestRuntimes first = await stamps.GetAsync(testContext.CancellationToken);
        File.Delete(bed.StampsFile);

        NewestRuntimes again = await stamps.GetAsync(testContext.CancellationToken);

        Assert.AreSame(first, again);
        Assert.IsFalse(File.Exists(bed.StampsFile), "the kept stamps not read or written again");
        _ = await bed.Check();
        Assert.IsTrue(File.Exists(bed.StampsFile), "a new run checks again");
    }

    [TestMethod]
    public async Task A_failed_redirect_gives_no_newest_and_the_stamps_an_earlier_check_kept()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);
        _ = await bed.Check();

        NewestRuntimes offline = await bed.Check();

        Assert.IsNull(offline.Newest);
        Assert.AreEqual(Usual, StampsFixtures.Text(offline.Earlier));
    }

    [TestMethod]
    public async Task A_failed_redirect_with_nothing_kept_gives_nothing()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);

        Assert.AreEqual(new NewestRuntimes(null, null), await bed.Check());
        Assert.IsFalse(File.Exists(bed.StampsFile), "no answer is never kept as one");
    }

    [TestMethod]
    [DataRow("{ damaged")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1","Versions":{"nvngx_dlss.dll":"not a version"}}""")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1","Versions":{"nvngx_dlss.dll":" 310.4.0"}}""")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1","Versions":{"nvngx_dlss.dll":"310.65536.0"}}""")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1","Versions":{"nvngx_dlss.dll":null}}""")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1","Versions":{"other.dll":"310.4.0"}}""")]
    [DataRow(/*lang=json,strict*/ """{"Tag":"v310.9.1"}""")]
    public async Task A_damaged_kept_file_reads_as_empty_and_is_written_anew(string damaged)
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);
        TestFiles.Plant(bed.StampsFile, damaged);

        NewestRuntimes newest = await bed.Check();
        NewestRuntimes offline = await bed.Check();

        Assert.AreEqual(3, bed.RawRequests("v310.9.1"));
        Assert.AreEqual(StampsFixtures.Text(newest.Newest), StampsFixtures.Text(offline.Earlier));
    }

    [TestMethod]
    [DataRow("{ damaged")]
    [DataRow(/*lang=json,strict*/ """{"Tag":" ","Versions":{"nvngx_dlss.dll":"310.4.0"}}""")]
    public async Task A_damaged_kept_file_with_no_answer_from_NVIDIA_gives_nothing(string damaged)
    {
        using StampsBed bed = new(testContext);
        TestFiles.Plant(bed.StampsFile, damaged);
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);

        Assert.AreEqual(new NewestRuntimes(null, null), await bed.Check());
    }

    [TestMethod]
    public async Task A_file_without_NVIDIAs_signature_leaves_its_family_without_a_newest_and_says_why()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        bed.Signatures.Unsigned.Add(KnownFiles.RayReconstruction);

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, FrameGeneration 310.5.2", StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "nvngx_dlssd.dll at v310.9.1 was refused", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_file_too_small_for_a_runtime_leaves_its_family_without_a_newest_and_says_why()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Tag("v310.9.1").Serve("v310.9.1", KnownFiles.Dlss, StampsFixtures.Dll("310.4.0.0")).Serve("v310.9.1", KnownFiles.RayReconstruction, StampsFixtures.Dll("310.3.0.0"))
            .Serve("v310.9.1", KnownFiles.FrameGeneration, new TestPe(TestPe.Amd64).WithVersion(new VersionBlock("310.5.2.0")).ToBytes());

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, RayReconstruction 310.3.0", StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "nvngx_dlssg.dll at v310.9.1 was refused", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_file_served_as_an_archive_is_refused_as_not_a_runtime_never_unpacked()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Tag("v310.9.1").Serve("v310.9.1", KnownFiles.Dlss, StampsFixtures.Dll("310.4.0.0")).Serve("v310.9.1", KnownFiles.RayReconstruction, StampsFixtures.Dll("310.3.0.0"))
            .Serve("v310.9.1", KnownFiles.FrameGeneration, GatherFiles.Zip((KnownFiles.FrameGeneration, StampsFixtures.Dll("310.5.2.0"))));

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, RayReconstruction 310.3.0", StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "nvngx_dlssg.dll at v310.9.1 was refused", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_file_with_no_version_leaves_its_family_without_a_newest_and_says_why()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Tag("v310.9.1").Serve("v310.9.1", KnownFiles.Dlss, StampsFixtures.Dll("310.4.0.0")).Serve("v310.9.1", KnownFiles.RayReconstruction, StampsFixtures.Dll("310.3.0.0"))
            .Serve("v310.9.1", KnownFiles.FrameGeneration, new TestPe(TestPe.Amd64) { Size = NvidiaFiles.MinRawSize }.ToBytes());

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, RayReconstruction 310.3.0", StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "nvngx_dlssg.dll at v310.9.1 carries no readable version", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Stamps_the_cache_cannot_keep_are_still_the_answer_and_the_failure_is_said()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        string notAFolder = Path.Join(bed.Net.CacheRoot, "not-a-folder");
        await File.WriteAllTextAsync(notAFolder, "a file where the stamps' folder would be", testContext.CancellationToken);
        bed.StampsFile = Path.Join(notAFolder, "nvidia-runtime-stamps.json");

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual(Usual, StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "could not be kept", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_file_the_cache_cannot_keep_leaves_its_family_without_a_newest_and_the_others_their_stamps()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        bed.Signatures.Failing.Add(KnownFiles.FrameGeneration);

        NewestRuntimes newest = await bed.Check();

        Assert.AreEqual("v310.9.1 310.9.1 (NVIDIA SDK): SuperResolution 310.4.0, RayReconstruction 310.3.0", StampsFixtures.Text(newest.Newest));
        StringAssert.Contains(bed.Log.LatestRecord.Message, "nvngx_dlssg.dll at v310.9.1 was refused", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_new_tag_none_of_whose_files_can_be_read_keeps_the_earlier_stamps()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = bed.Tag("v310.9.16");
        foreach (string file in KnownFiles.NgxRuntimes)
        {
            _ = bed.Server.Unreachable(GatherFiles.NvidiaRaw(file, "v310.9.16"));
        }

        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);
        _ = await bed.Check();

        NewestRuntimes failed = await bed.Check();
        NewestRuntimes offline = await bed.Check();

        Assert.AreEqual("v310.9.16 310.9.16 (NVIDIA SDK): ", StampsFixtures.Text(failed.Newest));
        Assert.AreEqual(Usual, StampsFixtures.Text(failed.Earlier));
        Assert.AreEqual(Usual, StampsFixtures.Text(offline.Earlier));
    }

    [TestMethod]
    public async Task A_new_tags_partial_stamps_never_replace_an_earlier_tags_whole_set()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = bed.Tag("v310.9.16").Serve("v310.9.16", "310.9.16.0", "310.9.16.0", "310.9.16.0");
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);
        _ = await bed.Check();
        bed.Signatures.Unsigned.Add(KnownFiles.RayReconstruction);

        NewestRuntimes partial = await bed.Check();
        NewestRuntimes offline = await bed.Check();

        Assert.AreEqual("v310.9.16 310.9.16 (NVIDIA SDK): SuperResolution 310.9.16, FrameGeneration 310.9.16", StampsFixtures.Text(partial.Newest));
        Assert.AreEqual(Usual, StampsFixtures.Text(offline.Earlier));
    }

    [TestMethod]
    public async Task A_family_refused_once_is_downloaded_again_by_the_next_check_and_the_others_are_not()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        bed.Signatures.Unsigned.Add(KnownFiles.RayReconstruction);
        _ = await bed.Check();
        bed.Signatures.Unsigned.Clear();

        NewestRuntimes again = await bed.Check();

        Assert.AreEqual("310.3.0", again.Newest!.VersionOf(RuntimeFamily.RayReconstruction));
        Assert.AreEqual(1, bed.Server.RequestsTo(GatherFiles.NvidiaRaw(KnownFiles.Dlss, "v310.9.1")));
    }

    [TestMethod]
    public async Task A_new_tag_is_downloaded_and_replaces_the_kept_stamps()
    {
        using StampsBed bed = new(testContext);
        _ = bed.Usual();
        _ = bed.Tag("v310.9.16").Serve("v310.9.16", "310.9.16.0", "310.9.16.0", "310.9.16.0");
        _ = bed.Server.Unreachable(MirrorBed.NvidiaLatest);
        _ = await bed.Check();

        NewestRuntimes newer = await bed.Check();
        NewestRuntimes offline = await bed.Check();

        Assert.AreEqual("310.9.16", newer.Newest!.VersionOf(RuntimeFamily.SuperResolution));
        Assert.AreEqual("v310.9.16", offline.Earlier!.Tag);
    }

    /// <summary>NVIDIA's runtimes through a download cache whose signature check refuses the files named, each check in a new run.</summary>
    private sealed class StampsBed : IDisposable
    {
        private readonly CancellationToken _cancellation;
        private readonly RunLoggers _loggers = new();
        private readonly DownloadCache _cache;

        public StampsBed(TestContext context)
        {
            _cancellation = context.CancellationToken;
            Net = new(context, TestBed.SingleAttempt);
            _cache = new(Net.Client, Net.CacheRoot, Signatures, Net.Time, new FakeLogger<DownloadCache>());
            StampsFile = Path.Join(Net.CacheRoot, "nvidia-runtime-stamps.json");
        }

        public TestBed Net { get; }

        public FakeServer Server => Net.Server;

        public NamedSigner Signatures { get; } = new();

        public FakeLogger<NvidiaStamps> Log { get; } = new();

        public string StampsFile { get; set; }

        /// <summary>NVIDIA's latest-release redirect names <paramref name="tag"/>.</summary>
        public StampsBed Tag(string tag)
        {
            Server.Redirect(MirrorBed.NvidiaLatest, $"https://github.com/{ComponentRepositories.Nvidia}/releases/tag/{tag}");
            return this;
        }

        /// <summary>The tag <c>v310.9.1</c> and its three runtimes, stamped lower than the tag: <see cref="NvidiaStampsTests.Usual"/>.</summary>
        public StampsBed Usual() => Tag("v310.9.1").Serve("v310.9.1", "310.4.0.0", "310.5.2.0", "310.3.0.0");

        /// <summary>The three runtimes at <paramref name="tag"/>, stamped with these versions.</summary>
        public StampsBed Serve(string tag, string dlss, string dlssg, string dlssd)
        {
            NvidiaServing.Runtimes(tag, dlss, dlssg, dlssd, (url, bytes) => _ = Server.AnswerBytes(url, bytes));
            return this;
        }

        /// <summary>NVIDIA's <paramref name="file"/> at <paramref name="tag"/> served as <paramref name="bytes"/>.</summary>
        public StampsBed Serve(string tag, string file, byte[] bytes)
        {
            _ = Server.AnswerBytes(GatherFiles.NvidiaRaw(file, tag), bytes);
            return this;
        }

        public int RawRequests(string tag) => Server.RawRequests(tag);

        /// <summary>One check, in a run of its own.</summary>
        public Task<NewestRuntimes> Check() => Stamps().GetAsync(_cancellation);

        /// <summary>The stamps of a run of their own, which a test may ask more than once.</summary>
        public NvidiaStamps Stamps()
        {
            ComponentRun run = new(Net.Client, _cache, Net.Time, _loggers, _cancellation);
            return new NvidiaStamps(run.Nvidia, new ComponentFiles(_cache), StampsFile, Net.Time, Log, _cancellation);
        }

        public void Dispose()
        {
            _loggers.Dispose();
            Net.Dispose();
        }
    }

    /// <summary>How a test builds NVIDIA's published files and reads the stamps.</summary>
    private static class StampsFixtures
    {
        /// <summary>A 64-bit runtime just large enough to be one, stamped <paramref name="version"/>.</summary>
        public static byte[] Dll(string version) => NvidiaServing.Runtime(version);

        public static string Text(RuntimeStamps? stamps) =>
            stamps is null ? "none" : $"{stamps.Tag} {stamps.Label}: " + string.Join(", ", stamps.Versions.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"));
    }

    /// <summary>
    /// NVIDIA's valid signature on every file except those whose path holds one of <see cref="Unsigned"/>, and a disk
    /// failure for those whose path holds one of <see cref="Failing"/>.
    /// </summary>
    private sealed class NamedSigner : ISignatureVerifier
    {
        public List<string> Unsigned { get; } = [];

        public List<string> Failing { get; } = [];

        public Task<SignatureCheck> CheckAsync(string path, CancellationToken cancellationToken) =>
            Failing.Exists(name => path.Contains(name, StringComparison.Ordinal)) ? Task.FromException<SignatureCheck>(new IOException("the disk failed"))
            : Task.FromResult(Unsigned.Exists(name => path.Contains(name, StringComparison.Ordinal)) ? FakeSigner.Unsigned : FakeSigner.SignedBy(FakeSigner.Nvidia));
    }
}
