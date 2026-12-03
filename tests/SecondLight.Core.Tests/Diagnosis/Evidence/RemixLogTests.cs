using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The Remix runtime's log: found through the .trex runtime, read whole, and each line kind with its look-alike.</summary>
[TestClass]
public sealed class RemixLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    // No corpus log carries a DLSS-NR line (its three Remix logs are the mod's own NRC lines): each line is the reference's quote of
    // the runtime's source (remix.py), stamped as the corpus's Remix lines are (148).
    public static IEnumerable<object[]> Golden =>
    [
        ["remix.dlssnr-loaded", @"[17:39:19.493] info:  [DLSS-NR] Loaded .trex\nvngx_dlssnr.dll"],
        ["remix.snippet-loaded", @"[17:39:19.493] info:  NVIDIA DLSS-NR snippet loaded from C:\Games\GTAIV\.trex\nvngx_dlssnr.dll"],
        ["remix.snippet-initialized", "[17:39:19.493] info:  [DLSS-NR] Snippet initialized"],
        ["remix.feature-created", "[17:39:19.493] info:  [DLSS-NR] Created the Neural Uplift feature (id 18, preset 0) at 1920x1080"],
        ["remix.frames-evaluated", "[17:39:19.493] info:  NVIDIA DLSS-NR evaluated (count=600)"],
        ["remix.failure", "[17:39:19.493] err:   NVIDIA DLSS-NR not available: NVSDK_NGX_Result_FAIL_FeatureNotSupported"],
        ["remix.failure", "[17:39:19.493] err:   nvngx_dlssnr.dll could not be loaded"],
        ["remix.frames-skipped", "[17:39:19.493] warn:  NVIDIA DLSS-NR skipped: no motion vectors this frame"],
        ["remix.inactive", "[17:39:19.493] info:  NVIDIA DLSS-NR inactive: rtx.neuralRendering.enable is False"],
    ];

    public static IEnumerable<object[]> Impostors =>
    [
        ["remix.dlssnr-loaded", "[17:39:24.298] info:  [RTX Neural Radiance Cache] NRC SDK: Loading the default network config data."],
        ["remix.feature-created", "[17:39:24.327] info:  [RTX Neural Radiance Cache] NRC v0.13 (22 January 2025) Context successfully initialized."],
        ["remix.frames-evaluated", "[17:39:19.493] info:  NVIDIA DLSS-NR evaluated"],
        ["remix.failure", "[17:39:19.493] info:  [DLSS-NR] Loaded .trex\\nvngx_dlssnr.dll"],
        ["remix.dlssnr-line", "[17:39:19.493] info:  NVIDIA DLSS-NR inactive: off"],
    ];

    [TestMethod]
    [DynamicData(nameof(Golden))]
    public void A_golden_line_is_read_as_its_kind(string kind, string line) => CollectionAssert.Contains(Kinds(line).ToList(), kind);

    [TestMethod]
    [DynamicData(nameof(Impostors))]
    public void A_look_alike_is_not_the_kind(string kind, string line) => CollectionAssert.DoesNotContain(Kinds(line).ToList(), kind);

    [TestMethod]
    public void A_tagged_line_is_also_read_as_a_line_of_the_pass() =>
        CollectionAssert.AreEqual((string[])["remix.snippet-initialized", "remix.dlssnr-line"], Kinds("[17:39:19.493] info:  [DLSS-NR] Snippet initialized").ToArray());

    [TestMethod]
    public void A_created_feature_and_an_evaluated_count_are_read_with_their_values()
    {
        SessionLines lines = RemixLog.Evidence(string.Join('\n', Golden.Select(row => (string)row[1])));

        Assert.AreEqual(("Neural Uplift", 18, 0, (PixelSize?)new PixelSize(1920, 1080)), RemixLog.Feature(lines.Last(RemixLog.FeatureCreated)!));
        Assert.AreEqual(600, RemixLog.Evaluated(lines.Last(RemixLog.FramesEvaluated)!));
    }

    [TestMethod]
    public void A_feature_without_its_size_has_none() =>
        Assert.IsNull(RemixLog.Feature(RemixLog.Evidence("[DLSS-NR] Created the Neural Uplift feature (id 18, preset 0)").Lines[0]).Size);

    [TestMethod]
    public void The_log_is_read_beside_the_runtime_s_parent_and_dated_against_the_install()
    {
        using var tree = GameTree.Of(
            TreeFile.Text("bin/.trex/d3d9.dll", "runtime"),
            new TreeFile("bin/rtx-remix/logs/remix-dxvk.log") { Content = "[10:00:00.000] info:  NVIDIA DLSS-NR evaluated (count=3)\n"u8.ToArray(), Modified = _installed.AddMinutes(1) });

        RemixReading reading = RemixLog.Read(tree.Root, _installed, TestContext.CancellationToken);

        Assert.AreEqual(tree.PathOf("bin/.trex"), reading.Runtime);
        Assert.AreEqual(LogState.Read, reading.Log.State);
        Assert.IsFalse(reading.Log.Stale);
        Assert.IsTrue(reading.Log.Evidence!.Has(RemixLog.FramesEvaluated));
    }

    [TestMethod]
    public void Without_a_runtime_there_is_no_log_to_read()
    {
        using var tree = GameTree.Of(TreeFile.Text("rtx-remix/logs/remix-dxvk.log", "[DLSS-NR] Snippet initialized"));

        RemixReading reading = RemixLog.Read(tree.Root, _installed, TestContext.CancellationToken);

        Assert.IsNull(reading.Runtime);
        Assert.AreEqual(LogState.Missing, reading.Log.State);
    }

    [TestMethod]
    [DynamicData(nameof(CorpusLogs.Remix), typeof(CorpusLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(CorpusLogs.Text(id, "remix"), _installed), _installed, RemixLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    private static IEnumerable<string> Kinds(string line) => RemixLog.Evidence(line).Lines.Select(read => read.Kind.Name);
}
