using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>OptiScaler's log: where it is found, its last run, and each line kind with the look-alike that is not it.</summary>
[TestClass]
public sealed class OptiScalerLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    // Each line is the corpus case's beside it, unless it says the reference's source.
    public static IEnumerable<object[]> Golden =>
    [
        ["optiscaler.nr-running", "[02:16:40.771133] [I] DlssNr_Dx12::Dispatch DLSS-NR running at 3840x2160, guides 2560x1440 (preset 0, intensity 1, style 0)", "042"],
        ["optiscaler.nr-timing", "[10:52:54.114672] [I] DlssNr_Dx12::Dispatch DLSS-NR cost: 5.79 ms total = 5.49 ms model + 0.30 ms ours (5% ours)", "225"],
        ["optiscaler.nr-timing", "[21:34:08.368508] [I] DlssNr_Dx12::Dispatch DLSS-NR elapsed: 6.72 ms total, 6.60 ms model, 0.12 ms surrounding work (2%; intervals may include other GPU work)", "168"],
        ["optiscaler.nr-finished", "[00:30:05.339430] [I] DlssNr_Dx12::State::ApplyFinishedColor DLSS-NR finished picture: 3600 frames, 3840x2160, OptiScaler FG false", "311"],
        ["optiscaler.nr-failure", "[22:13:17.828174] [I] `anonymous-namespace'::ReportScalingRatios DLSS-NR the model's own scaling ratios: MaxPerf=1.0000 UltraPerformance=refused", "579"],
        ["optiscaler.nr-frame-skipped", "[10:00:00.000000] [W] DlssNr_Dx12::Dispatch DLSS-NR did not run: the upscaler could not restore state this frame", "reference: routes.py _one_frame"],
        ["optiscaler.nr-setting", "[12:37:56.026887] [I] DlssNr.WorkingScale: 0.75", "556"],
        ["optiscaler.forwarder-loaded", "[22:13:17.827499] [I] `anonymous-namespace'::EnsureForwarder DLSS-NR forwarder loaded from C:\\Games\\bin\\x64_dx12\\nvngx.dll_dlssnr.dll", "579"],
        ["optiscaler.input-seen", "[10:00:00.000000] [I] XeSS Version: 1.3.1", "reference: model.py _INPUT_SEEN"],
        ["optiscaler.input-never", "[22:49:00.660135] [W] Config::CheckUpscalerFiles libxess.dll not found!", "997"],
        ["optiscaler.vulkan-swapchain", "[10:00:00.000000] [I] Vulkan is creating swapchain", "reference: routes.py _analyse_optiscaler"],
        ["optiscaler.present-result", "[12:52:30.862429] [E] LocalPresent Original present result: 887A0005", "089"],
        ["optiscaler.fg-present-failed", "[14:49:37.121317] [W] StreamlineHooks::streamlineLogCallback [14-49-37][streamline][warn][tid:33008][74s:528ms:254us]dlfgPresent.cpp:2054[presentFrame] Async present failed (0x887A0001", "768"],
        ["optiscaler.minidump", "[09:12:42.324190] [E] StreamlineHooks::streamlineLogCallback [09-12-42][streamline][error][tid:12348][12s:004ms:220us]exception.cpp:75[writeMiniDump] Exception detected - thread 12348", "020"],
        ["optiscaler.unload", "[23:16:17.584661] [I] DLL_PROCESS_DETACH", "041"],
        ["optiscaler.unload", "[23:16:17.584666] [I] Unloading OptiScaler", "041"],
        ["optiscaler.ngx-parameters-destroyed", "[19:12:32.347156] [I] TryDestroyNGXParameters Calling NVFree", "289"],
        ["optiscaler.feature-released", "[19:12:32.341529] [I] NVSDK_NGX_D3D12_ReleaseFeature releasing feature with id 1000001", "289"],
    ];

    // Each look-alike is not the kind beside it.
    public static IEnumerable<object[]> Impostors =>
    [
        ["optiscaler.nr-running", "[10:00:00.000000] [I] DLSS-NR running at 3840x2160 skipped: no motion vectors"],
        ["optiscaler.nr-running", "[10:00:00.000000] [I] Upscaler running at 3840x2160"],
        ["optiscaler.nr-timing", "[10:00:00.000000] [I] DlssNr.DispatchInterval: 16 ms"],
        ["optiscaler.nr-timing", "[10:00:00.000000] [E] DLSS-NR create failed after cost: 4.00 ms total"],
        ["optiscaler.nr-finished", "[10:00:00.000000] [I] DLSS-NR finished picture: 0 frames"],
        ["optiscaler.nr-failure", "[01:01:04.168091] [I] DlssNr::NgxDiagnostics::FileReport NR diagnostic runtime module found but its path is unavailable"],
        ["optiscaler.nr-failure", "[10:00:00.000000] [I] DLSS-NR supersample: upscaler unavailable, falling back to a blocky enlarge."],
        ["optiscaler.nr-failure", "[10:00:00.000000] [W] DLSS-NR did not run: the upscaler could not restore state this frame"],
        ["optiscaler.nr-frame-skipped", "[10:00:00.000000] [W] DLSS-NR did not run: it already failed this session"],
        ["optiscaler.nr-setting", "[10:00:00.000000] [I] DlssNr_Dx12::Dispatch DLSS-NR running at 1920x1080"],
        ["optiscaler.input-seen", "[22:49:00.660135] [W] Config::CheckUpscalerFiles libxess.dll not found!"],
        ["optiscaler.present-result", "[10:00:00.000000] [E] LocalPresent Original present result: 887A000"],
        ["optiscaler.fg-present-failed", "[12:52:30.862429] [E] LocalPresent Original present result: 887A0005"],
        ["optiscaler.minidump", "[10:00:00.000000] [I] Exception detected in the game"],
        ["optiscaler.unload", "[10:00:00.000000] [I] Loading OptiScaler"],
    ];

    [TestMethod]
    [DynamicData(nameof(Golden))]
    public void A_golden_line_is_read_as_its_kind(string kind, string line, string source) =>
        Assert.AreEqual(kind, Kinds(line).Single(), $"source {source}");

    [TestMethod]
    [DynamicData(nameof(Impostors))]
    public void A_look_alike_is_not_the_kind(string kind, string line) => CollectionAssert.DoesNotContain(Kinds(line).ToList(), kind);

    [TestMethod]
    public void A_line_of_work_is_read_with_its_size_milliseconds_and_frames()
    {
        var lines = SessionLines.Of(string.Join('\n', Golden.Select(row => (string)row[1])), OptiScalerLog.Kinds);

        Assert.AreEqual(new PixelSize(3840, 2160), OptiScalerLog.RunningSize(lines.Last(OptiScalerLog.NrRunning)!));
        Assert.AreEqual((5.79, 5.49), OptiScalerLog.Milliseconds(lines.Of(OptiScalerLog.NrTiming).First()));
        Assert.AreEqual((6.72, 6.60), OptiScalerLog.Milliseconds(lines.Last(OptiScalerLog.NrTiming)!));
        Assert.AreEqual(3600, OptiScalerLog.FinishedFrames(lines.Last(OptiScalerLog.NrFinished)!));
        Assert.AreEqual("887A0005", OptiScalerLog.PresentCode(lines.Last(OptiScalerLog.PresentResult)!));
        Assert.AreEqual(12, OptiScalerLog.DumpSeconds(lines.Last(OptiScalerLog.MiniDump)!));
    }

    [TestMethod]
    public void A_timing_with_a_decimal_comma_and_no_model_reads_its_total_only()
    {
        LogLine line = OptiScalerLog.Evidence("[10:00:00.000000] [I] DLSS-NR cost: 7,41 ms total").Lines.Single();

        Assert.AreEqual((7.41, null), OptiScalerLog.Milliseconds(line));
    }

    [TestMethod]
    public void A_dump_without_its_offset_has_no_seconds() =>
        Assert.IsNull(OptiScalerLog.DumpSeconds(OptiScalerLog.Evidence("[10:00:00.000000] [E] [writeMiniDump] Exception detected").Lines.Single()));

    [TestMethod]
    public void The_last_run_starts_where_the_clock_jumps_back_more_than_a_minute()
    {
        const string text = "[20:00:00.000000] [I] old run\n[20:00:30.000000] [I] old\n[09:00:00.000000] [I] new run\n[09:00:01.000000] [I] new\n";

        Assert.AreEqual("[09:00:00.000000] [I] new run\n[09:00:01.000000] [I] new\n", OptiScalerLog.LastRun(text));
    }

    [TestMethod]
    public void A_small_step_back_from_threads_writing_out_of_order_is_one_run()
    {
        const string text = "[10:00:30.000000] [I] a\n[10:00:00.000000] [I] sixty seconds back, no more\n";

        Assert.AreEqual(text, OptiScalerLog.LastRun(text));
    }

    [TestMethod]
    public void A_clock_wrapping_past_midnight_is_one_run()
    {
        const string text = "[23:58:30.000000] [I] before midnight\nunstamped\n[00:01:00.000000] [I] after\n";

        Assert.AreEqual(text, OptiScalerLog.LastRun(text));
    }

    [TestMethod]
    public void A_jump_back_that_only_looks_like_a_wrap_still_cuts()
    {
        // 23:00 is not in the day's last 300 s, so a jump to 00:01 is a new run.
        const string text = "[23:00:00.000000] [I] old\n[00:01:00.000000] [I] new\n";

        Assert.AreEqual("[00:01:00.000000] [I] new\n", OptiScalerLog.LastRun(text));
    }

    [TestMethod]
    public void The_log_beside_the_executable_is_read_before_the_logs_folder()
    {
        using var tree = GameTree.Of(TreeFile.Text("OptiScaler.log", "beside"), TreeFile.Text("Logs/a.log", "below"));

        Assert.AreEqual(tree.PathOf("OptiScaler.log"), OptiScalerLog.Find(tree.Root));
    }

    [TestMethod]
    public void Without_a_log_beside_it_the_newest_of_the_logs_folder_is_read()
    {
        using var tree = GameTree.Of(
            new TreeFile("Logs/old.log") { Content = "old"u8.ToArray(), Modified = _installed },
            new TreeFile("Logs/new.log") { Content = "new"u8.ToArray(), Modified = _installed.AddMinutes(5) },
            new TreeFile("Logs/newer.txt") { Content = "not a log"u8.ToArray(), Modified = _installed.AddMinutes(9) });

        Assert.AreEqual(tree.PathOf("Logs/new.log"), OptiScalerLog.Find(tree.Root));
    }

    [TestMethod]
    public void With_no_log_and_no_logs_folder_there_is_no_log()
    {
        using var tree = new GameTree();

        Assert.IsNull(OptiScalerLog.Find(tree.Root));
        Assert.AreEqual(LogState.Missing, OptiScalerLog.Read(tree.Root, _installed).State);
    }

    [TestMethod]
    public void A_logs_path_that_is_a_file_is_no_log()
    {
        using var tree = GameTree.Of(TreeFile.Text("Logs", "a file where the folder would be"));

        Assert.IsNull(OptiScalerLog.Find(tree.Root));
    }

    [TestMethod]
    public void A_log_read_from_the_folder_is_cut_to_its_last_run_and_dated_against_the_install()
    {
        using var tree = GameTree.Of(new TreeFile("OptiScaler.log")
        {
            Content = "[20:00:00.000000] [I] DLSS-NR running at 1920x1080\n[09:00:00.000000] [I] DLL_PROCESS_DETACH\n"u8.ToArray(),
            Modified = _installed.AddMinutes(-5),
        });

        LogReading<SessionLines> reading = OptiScalerLog.Read(tree.Root, _installed);

        Assert.AreEqual(LogState.Read, reading.State);
        Assert.IsTrue(reading.Stale);
        Assert.AreEqual("optiscaler.unload", reading.Evidence!.Lines.Single().Kind.Name);
    }

    [TestMethod]
    public void Lines_after_a_line_count_the_session_s_lines_with_text()
    {
        SessionLines lines = OptiScalerLog.Evidence("[10:00:00.000000] [E] [writeMiniDump] Exception detected\nteardown\n\n   \n[10:00:01.000000] [I] Unloading OptiScaler\n");

        Assert.AreEqual(3, lines.Count);
        Assert.AreEqual(2, lines.After(lines.Last(OptiScalerLog.MiniDump)!));
        Assert.AreEqual(0, lines.After(lines.Last(OptiScalerLog.Unload)!));
        Assert.IsTrue(lines.Has(OptiScalerLog.Unload));
        Assert.IsFalse(lines.Has(OptiScalerLog.ForwarderLoaded));
        Assert.ThrowsExactly<ArgumentException>(() => lines.After(lines.Last(OptiScalerLog.Unload)! with { }));
    }

    [TestMethod]
    [DynamicData(nameof(CorpusLogs.Opti), typeof(CorpusLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(CorpusLogs.Text(id, "opti"), _installed), _installed, OptiScalerLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    private static IEnumerable<string> Kinds(string line) => OptiScalerLog.Evidence(line).Lines.Select(read => read.Kind.Name);
}
