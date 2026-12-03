using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The 64-bit helper's log read as evidence, and tied to the feed's launch by the two logs' clocks.</summary>
[TestClass]
public sealed class HostEvidenceTests
{
    private const string Banner = "10:00:00.000  dlss5-feed-host64 1.19.0 (built Oct 11 2026 07:49:34) started\n";

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Host), typeof(EvidenceLogs))]
    public void Every_corpus_helper_log_reads_without_a_reader_failure(string id)
    {
        LogReading<HostEvidence> reading = HostLog.Read(LogText.Of(EvidenceLogs.Text(id, "host"), DateTimeOffset.UnixEpoch), installed: null);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    [TestMethod]
    public void The_helpers_add_on_switch_NGX_and_frames_are_read()
    {
        // Cases 482 and 511.
        var started = HostEvidence.Of(EvidenceLogs.Text("482", "host"));
        var ran = HostEvidence.Of(EvidenceLogs.Text("511", "host"));

        Assert.AreEqual("renodx-dlss5.addon64", started.Session.Facts(HostLog.AddOnFile).Single().Value);
        Assert.AreEqual("v0.2026.923.307", started.Session.Facts(HostLog.AddOnVersion).Single().Value);
        Assert.IsTrue(started.Session.Facts(HostLog.NeuralUplift).Single().Value);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 52, 842), started.Session.Of(HostLog.NgxInit).Single().Clock);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 34, 848), started.Session.First(HostLog.Said)?.Clock);
        Assert.AreEqual(1800, DecisiveEvidence.Join(null, ran, null).MostFrames);
        Assert.AreEqual(new PixelSize(2560, 1440), ran.Session.Facts(HostLog.Decisive.FeatureReady).Single().Value);
        Assert.IsTrue(ran.Session.Has(HostLog.GotRuntime));
        Assert.HasCount(1, ran.Session.Of(HostLog.Decisive.NgxInitialised));
    }

    [TestMethod]
    public void The_helpers_fault_stacks_are_its_own_decisive_lines()
    {
        // Case 917.
        var evidence = HostEvidence.Of(EvidenceLogs.Text("917", "host"));

        IReadOnlyList<Fact<FaultStack>> stacks = evidence.Session.Facts(HostLog.Decisive.FaultStack);
        Assert.AreEqual("host.fault-stack", stacks[0].Line.Kind.Name);
        Assert.AreEqual("D3D12Core.dll", stacks[0].Value.Modules[0]);
        Assert.IsTrue(stacks[1].Value.Crash);
    }

    [TestMethod]
    public void A_lost_device_and_the_neural_consumers_outcome_are_read_from_the_last_run()
    {
        string text = "09:00:00.000  dlss5-feed-host64 1.18.0 (built Sep 1 2026 07:49:34) started\n09:00:01.000  [host] Present failed 0x887A0005\n"
            + Banner + "10:00:01.000  [host] Present failed 0x887a0005\n10:00:02.000  [host] neural consumer outcome: feature 18 failed\n10:00:03.000  [host] NeuralUplift=0 (user-set; leaving it alone)";

        var evidence = HostEvidence.Of(text);

        Assert.AreEqual("0x887a0005", evidence.Session.Facts(HostLog.DeviceRemoved).Single().Value);
        Assert.AreEqual("feature 18 failed", evidence.Session.Facts(HostLog.ConsumerOutcome).Single().Value);
        Assert.IsFalse(evidence.Session.Facts(HostLog.NeuralUplift).Single().Value);
        Assert.HasCount(1, evidence.Session.Of(HostLog.Banner));
        Assert.AreNotEqual(0, evidence.Session.Count);
    }

    [TestMethod]
    public void NGXs_copied_block_is_removed_from_the_helpers_log_too()
    {
        var evidence = HostEvidence.Of(Banner + "10:00:01.000  ===== NGX's own log of the failure above =====\n[NGX] frame 4 evaluated\nend of NGX's own log\n10:00:02.000  [host] frame 1 evaluated");

        Assert.AreEqual(1, DecisiveEvidence.Join(null, evidence, null).MostFrames);
    }

    [TestMethod]
    [DataRow("10:00:00.000", "10:00:05.000", true, DisplayName = "5 s after host spawned")]
    [DataRow("10:00:00.000", "09:59:50.000", true, DisplayName = "10 s before")]
    [DataRow("10:00:00.000", "09:59:49.000", false, DisplayName = "11 s before")]
    [DataRow("10:00:00.000", "10:03:00.000", true, DisplayName = "180 s after")]
    [DataRow("10:00:00.000", "10:03:01.000", false, DisplayName = "181 s after")]
    [DataRow("23:59:30.000", "00:01:00.000", true, DisplayName = "past midnight")]
    public void The_helpers_run_belongs_to_this_launch_within_10_s_before_to_180_s_after_host_spawned(string spawned, string first, bool tied)
    {
        var feed = FeedEvidence.Of($"{spawned}  [feed32] host spawned (pid 1): \"C:\\Games\\X\\host64\\dlss5-feed-host64.exe\" 2");
        var host = HostEvidence.Of($"{first}  dlss5-feed-host64 1.19.0 (built Oct 11 2026 07:49:34) started\n{first}  [host] DLSS 5 add-on file: renodx-dlss5.addon64");

        Assert.AreEqual(tied, host.TiedTo(feed).Tied);
    }

    [TestMethod]
    public void Without_its_banner_the_helper_is_timed_by_its_first_stamped_line()
    {
        // Case 482: its excerpt holds no banner; its first [host] line is 7 ms after the feed's host spawned.
        Tie tie = HostEvidence.Of(EvidenceLogs.Text("482", "host")).TiedTo(FeedEvidence.Of(EvidenceLogs.Text("482", "feed")));

        Assert.IsTrue(tie.Tied);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 34, 848), tie.Ours?.Clock);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 34, 841), tie.Theirs?.Clock);
    }

    [TestMethod]
    public void The_banner_times_the_helper_before_its_first_line()
    {
        var feed = FeedEvidence.Of("10:00:00.000  [feed32] host spawned (pid 1)");

        Tie tie = HostEvidence.Of(Banner + "10:05:00.000  [host] frame 1 evaluated").TiedTo(feed);

        Assert.IsTrue(tie.Tied);
        Assert.AreEqual(HostLog.Banner, tie.Ours?.Kind);
    }

    [TestMethod]
    public void Without_a_clock_on_both_sides_the_helper_is_not_tied()
    {
        var banner = HostEvidence.Of(Banner + "10:00:01.000  [host] frame 1 evaluated");
        var unstamped = HostEvidence.Of("[host] frame 1 evaluated");
        var feed = FeedEvidence.Of("10:00:00.000  [feed32] host spawned (pid 1)");

        Assert.AreEqual(new Tie(false, banner.Session.First(HostLog.Banner), null), banner.TiedTo(FeedEvidence.Of(string.Empty)));
        Assert.AreEqual(new Tie(false, null, feed.Session.Last(FeedLog.HostSpawned)), unstamped.TiedTo(feed));
    }
}
