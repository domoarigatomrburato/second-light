using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>OptiScaler's log: where it is found, its last run, and each line kind with the look-alike that is not it.</summary>
[TestClass]
public sealed class OptiScalerLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);



    [TestMethod]
    public void A_line_of_work_is_read_with_its_size_milliseconds_and_frames()
    {
        // Cases 042, 225, 168, 311, 089 and 020.
        SessionLines lines = OptiScalerLog.Evidence(
            "[02:16:40.771133] [I] DlssNr_Dx12::Dispatch DLSS-NR running at 3840x2160, guides 2560x1440 (preset 0, intensity 1, style 0)\n"
            + "[10:52:54.114672] [I] DlssNr_Dx12::Dispatch DLSS-NR cost: 5.79 ms total = 5.49 ms model + 0.30 ms ours (5% ours)\n"
            + "[10:52:54.114672] [I] DlssNr_Dx12::Dispatch DLSS-NR elapsed: 6.72 ms total, 6.60 ms model, 0.12 ms surrounding work (2%; intervals may include other GPU work)\n"
            + "[10:52:55.339430] [I] DlssNr_Dx12::State::ApplyFinishedColor DLSS-NR finished picture: 3600 frames, 3840x2160, OptiScaler FG false\n"
            + "[12:52:30.862429] [E] LocalPresent Original present result: 887a0005\n"
            + "[12:52:31.324190] [E] StreamlineHooks::streamlineLogCallback [09-12-42][streamline][error][tid:12348][12s:004ms:220us]exception.cpp:75[writeMiniDump] Exception detected - thread 12348\n");

        Assert.AreEqual(new PixelSize(3840, 2160), lines.Last(OptiScalerLog.NrRunning)!.Value);
        Assert.AreEqual((5.79, 5.49), lines.First(OptiScalerLog.NrTiming)!.Value);
        Assert.AreEqual((6.72, 6.60), lines.Last(OptiScalerLog.NrTiming)!.Value);
        Assert.AreEqual(3600, lines.Last(OptiScalerLog.NrFinished)!.Value);
        Assert.AreEqual("887A0005", lines.Last(OptiScalerLog.PresentResult)!.Value);
        Assert.AreEqual(12, lines.Last(OptiScalerLog.MiniDump)!.Value);
    }

    [TestMethod]
    public void A_timing_with_a_decimal_comma_and_no_model_reads_its_total_only()
    {
        SessionLines lines = OptiScalerLog.Evidence("[10:00:00.000000] [I] DLSS-NR cost: 7,41 ms total");

        Assert.AreEqual((7.41, null), lines.Last(OptiScalerLog.NrTiming)!.Value);
    }

    [TestMethod]
    public void A_dump_without_its_offset_has_no_seconds() =>
        Assert.IsNull(OptiScalerLog.Evidence("[10:00:00.000000] [E] [writeMiniDump] Exception detected").Last(OptiScalerLog.MiniDump)!.Value);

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
    public void A_logs_folder_that_cannot_be_listed_is_an_unreadable_log_not_a_missing_one()
    {
        using var tree = GameTree.Of(TreeFile.Text("Logs/a.log", "below"));
        Access.Deny(tree.PathOf("Logs"));

        Assert.AreEqual(LogState.Unreadable, OptiScalerLog.Read(tree.Root, _installed).State);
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
        Assert.AreEqual(LogAge.BeforeInstall, reading.Age);
        Assert.AreEqual("optiscaler.unload", reading.Evidence!.Lines.Single().Kind.Name);
    }

    [TestMethod]
    public void Lines_after_a_line_count_the_session_s_lines_with_text()
    {
        SessionLines lines = OptiScalerLog.Evidence("[10:00:00.000000] [E] [writeMiniDump] Exception detected\nteardown\n\n   \n[10:00:01.000000] [I] Unloading OptiScaler\n");

        Assert.AreEqual(3, lines.Count);
        Assert.AreEqual(2, lines.After(lines.Last(OptiScalerLog.MiniDump)!.Line));
        Assert.AreEqual(0, lines.After(lines.Last(OptiScalerLog.Unload)!));
        Assert.IsTrue(lines.Has(OptiScalerLog.Unload));
        Assert.IsFalse(lines.Has(OptiScalerLog.ForwarderLoaded));
        Assert.ThrowsExactly<ArgumentException>(() => lines.After(new LogLine(OptiScalerLog.Unload, "Unloading OptiScaler", null, 99)));
    }

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Opti), typeof(EvidenceLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(EvidenceLogs.Text(id, "opti"), _installed), _installed, OptiScalerLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

}
