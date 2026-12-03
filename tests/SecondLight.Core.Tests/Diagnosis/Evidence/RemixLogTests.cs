using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The Remix runtime's log: found through the .trex runtime, read whole, and each line kind with its look-alike.</summary>
[TestClass]
public sealed class RemixLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);



    [TestMethod]
    public void A_tagged_line_is_also_read_as_a_line_of_the_pass() =>
        CollectionAssert.AreEqual((string[])["remix.snippet-initialized", "remix.dlssnr-line"], Kinds("[17:39:19.493] info:  [DLSS-NR] Snippet initialized").ToArray());

    [TestMethod]
    public void A_created_feature_and_an_evaluated_count_are_read_with_their_values()
    {
        // remix.py, as the reference quotes it.
        SessionLines lines = RemixLog.Evidence(
            "[17:39:19.493] info:  [DLSS-NR] Created the Neural Uplift feature (id 18, preset 0) at 1920x1080\n[17:39:19.493] info:  NVIDIA DLSS-NR evaluated (count=600)\n");

        Assert.AreEqual(new RemixFeature("Neural Uplift", 18, 0, new PixelSize(1920, 1080)), lines.Last(RemixLog.FeatureCreated)!.Value);
        Assert.AreEqual(600, lines.Last(RemixLog.FramesEvaluated)!.Value);
    }

    [TestMethod]
    public void A_feature_without_its_size_has_none() =>
        Assert.IsNull(RemixLog.Evidence("[DLSS-NR] Created the Neural Uplift feature (id 18, preset 0)").Last(RemixLog.FeatureCreated)!.Value.Size);

    [TestMethod]
    public void The_log_is_read_beside_the_runtime_s_parent_and_dated_against_the_install()
    {
        using var tree = GameTree.Of(
            TreeFile.Text("bin/.trex/d3d9.dll", "runtime"),
            new TreeFile("bin/rtx-remix/logs/remix-dxvk.log") { Content = "[10:00:00.000] info:  NVIDIA DLSS-NR evaluated (count=3)\n"u8.ToArray(), Modified = _installed.AddMinutes(1) });

        LogReading<SessionLines> reading = RemixLog.Read(tree.PathOf("bin/.trex"), _installed);

        Assert.AreEqual(LogState.Read, reading.State);
        Assert.AreEqual(LogAge.SinceInstall, reading.Age);
        Assert.IsTrue(reading.Evidence!.Has(RemixLog.FramesEvaluated));
    }

    [TestMethod]
    public void Without_a_runtime_there_is_no_log_to_read() => Assert.AreEqual(LogState.Missing, RemixLog.Read(runtime: null, _installed).State);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Remix), typeof(EvidenceLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(EvidenceLogs.Text(id, "remix"), _installed), _installed, RemixLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    private static IEnumerable<string> Kinds(string line) => RemixLog.Evidence(line).Lines.Select(read => read.Kind.Name);
}
