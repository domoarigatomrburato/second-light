using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The standalone add-on's log: one file for every game, its last session, its kinds, and whose it can be.</summary>
[TestClass]
public sealed class StandaloneLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    // Each line is the corpus case's beside it, unless it says the reference's source.
    public static IEnumerable<object[]> Golden =>
    [
        ["standalone.contract-ready", "22:50:54.846 standalone contract ready: NR=feature 18 active passes=1 requested=1 at 3840x2160, DLAA (DLAA preset L) -> 3840x2160, DLSS-G=ready", "761"],
        ["standalone.frame", "19:52:50.028 on-present frame 7200: NR=Success passes=1 pass2_evals=0 pass3_evals=0, DLAA=Success, model=2", "744"],
        ["standalone.pipeline-failed", "10:00:00.000 standalone pipeline FAILED at create NR feature", "reference: routes.py _analyse_standalone"],
        ["standalone.runtime-missing", "10:00:00.000 required private runtime dependency missing: nvngx_dlssnr.dll", "reference: model.py _STANDALONE_NO_RUNTIME"],
        ["standalone.no-ngx-core", "10:00:00.000 NGX core: no _nvngx.dll found in the driver store", "reference: routes.py _analyse_standalone"],
        ["standalone.vort-flow", "10:00:00.000 same-frame VORT optical flow active", "reference: routes.py _analyse_standalone"],
        ["standalone.zero-motion", "18:05:31.793 same-frame optical-flow path unavailable; internal zero-motion fallback will be used", "212"],
        ["standalone.zero-motion", "10:00:00.000 running on fallback guides", "reference: routes.py _analyse_standalone"],
        ["standalone.fg-unavailable", "10:00:00.000 DLSS-G runtime unavailable: no nvngx_dlssg.dll", "reference: routes.py _analyse_standalone"],
        ["standalone.fg-disabled", "10:00:00.000 DLSS-G present failed; falling back to real frames", "reference: routes.py _analyse_standalone"],
        ["standalone.fg-disabled", "10:00:00.000 frame generation disabled for this session", "reference: routes.py _analyse_standalone"],
        ["standalone.presentation-failed", "10:00:00.000 native presentation initialization failed at CreateWindow: hr=0x80004005", "reference: routes.py _analyse_standalone"],
        ["standalone.presentation-failed", "10:00:00.000 native presentation failed: proxy UI thread/window error", "reference: routes.py _analyse_standalone (1.7.x)"],
        ["standalone.waiting-for-frame", "10:00:00.000 waiting for a valid Vulkan shared frame", "reference: routes.py _analyse_standalone"],
        ["standalone.session-ending", "23:13:49.397 game legacy graphics device is being destroyed; standalone session ending", "458"],
        ["standalone.clean-shutdown", "01:10:06.517 startup recovery marker cleared: clean process shutdown", "707"],
    ];

    public static IEnumerable<object[]> Impostors =>
    [
        ["standalone.contract-ready", "10:00:00.000 presentation contract candidate: capture=2560x1440 work=2560x1440; waiting for stability"],
        ["standalone.frame", "10:00:00.000 source capture discontinuity observed: previous=480 current=484"],
        ["standalone.pipeline-failed", "10:00:00.000 standalone pipeline ready"],
        ["standalone.vort-flow", "18:05:31.793 same-frame optical-flow path unavailable; internal zero-motion fallback will be used"],
        ["standalone.presentation-failed", "10:00:00.000 post-ReShade native presentation active"],
        ["standalone.waiting-for-frame", "10:00:00.000 waiting for stability"],
        ["standalone.session-ending", "10:00:00.000 primary runtime teardown quiesced proxy presentation before backbuffer destruction"],
        ["standalone.clean-shutdown", "10:00:00.000 process shutdown requested"],
    ];

    [TestMethod]
    [DynamicData(nameof(Golden))]
    public void A_golden_line_is_read_as_its_kind(string kind, string line, string source) =>
        Assert.AreEqual(kind, Kinds(line).Single(), $"source {source}");

    [TestMethod]
    [DynamicData(nameof(Impostors))]
    public void A_look_alike_is_not_the_kind(string kind, string line) => CollectionAssert.DoesNotContain(Kinds(line).ToList(), kind);

    [TestMethod]
    public void A_frame_and_a_contract_are_read_with_their_number_and_detail()
    {
        var lines = SessionLines.Of(string.Join('\n', Golden.Select(row => (string)row[1])), StandaloneLog.Kinds);

        Assert.AreEqual(7200, StandaloneLog.FrameNumber(lines.Last(StandaloneLog.Frame)!));
        Assert.AreEqual("create NR feature", StandaloneLog.Detail(lines.Last(StandaloneLog.PipelineFailed)!));
        StringAssert.StartsWith(StandaloneLog.Detail(lines.Last(StandaloneLog.ContractReady)!), "NR=feature 18", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_frame_number_too_large_for_a_number_is_none() =>
        Assert.IsNull(StandaloneLog.FrameNumber(StandaloneLog.Evidence("10:00:00.000 on-present frame 99999999999: NR=Success").Lines.Single()));

    [TestMethod]
    public void The_session_is_cut_at_the_last_attach_line()
    {
        const string text = "09:00:00.000 dlssnr attached; requested profile=sRGB\n09:00:01.000 on-present frame 5: NR=Success\n"
            + "10:00:00.000 dlssnr attached; requested profile=sRGB\n10:00:01.000 standalone session ending\n";

        SessionLines lines = StandaloneLog.Evidence(text);

        Assert.IsFalse(lines.Has(StandaloneLog.Frame));
        Assert.IsTrue(lines.Has(StandaloneLog.SessionEnding));
        Assert.AreEqual(2, lines.Count);
    }

    [TestMethod]
    public void The_log_is_in_the_local_app_data_folder_and_nowhere_without_one()
    {
        Assert.AreEqual(Path.Join("L", "RHI", "Logs", "standalone-dlssnr.log"), StandaloneLog.PathIn(new HostFolders(null, "L", null, null, null)));
        Assert.IsNull(StandaloneLog.PathIn(new HostFolders(null, null, null, null, null)));
    }

    [TestMethod]
    [DynamicData(nameof(CorpusLogs.Standalone), typeof(CorpusLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(CorpusLogs.Text(id, "standalone"), _installed), _installed, StandaloneLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    private static IEnumerable<string> Kinds(string line) => StandaloneLog.Evidence(line).Lines.Select(read => read.Kind.Name);
}
