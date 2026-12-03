using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The 64-bit helper's log read as evidence, and tied to the feed's launch by the two logs' clocks.</summary>
[TestClass]
public sealed class HostEvidenceTests
{
    private const string Banner = "10:00:00.000  dlss5-feed-host64 1.19.0 (built Oct 11 2026 07:49:34) started\n";

    [TestMethod]
    public void Every_corpus_helper_log_reads_without_a_reader_failure()
    {
        foreach ((string id, string text) in EvidenceLogs.All("host"))
        {
            LogReading<HostEvidence> reading = HostLog.Read(LogText.Of(text, DateTimeOffset.UnixEpoch), installed: null);

            Assert.IsNull(reading.Failure, id);
            Assert.IsNotNull(reading.Evidence, id);
        }
    }

    [TestMethod]
    public void The_helpers_add_on_switch_NGX_and_frames_are_read()
    {
        // Cases 482 and 511.
        var started = HostEvidence.Of(EvidenceLogs.Text("482", "host"));
        var ran = HostEvidence.Of(EvidenceLogs.Text("511", "host"));

        Assert.AreEqual("renodx-dlss5.addon64", started.AddOnFile.Single().Value);
        Assert.AreEqual("v0.2026.923.307", started.AddOnVersion.Single().Value);
        Assert.IsTrue(started.NeuralUplift.Single().Value);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 52, 842), started.NgxInit.Single().Clock);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 34, 848), started.FirstSaid?.Clock);
        Assert.AreEqual(1800, ran.Decisive.MostFrames);
        Assert.AreEqual(new PixelSize(2560, 1440), ran.Decisive.FeatureReady.Single().Value);
        Assert.IsNotEmpty(ran.GotRuntime);
        Assert.HasCount(1, ran.Decisive.NgxInitialised);
    }

    [TestMethod]
    public void The_helpers_fault_stacks_are_its_own_decisive_lines()
    {
        // Case 917.
        var evidence = HostEvidence.Of(EvidenceLogs.Text("917", "host"));

        Assert.AreEqual("host.fault-stack", evidence.Decisive.Stacks[0].Line.Kind.Name);
        Assert.AreEqual("D3D12Core.dll", evidence.Decisive.Stacks[0].Modules[0]);
        Assert.IsTrue(evidence.Decisive.Stacks[1].Crash);
    }

    [TestMethod]
    public void A_lost_device_and_the_neural_consumers_outcome_are_read_from_the_last_run()
    {
        string text = "09:00:00.000  dlss5-feed-host64 1.18.0 (built Sep 1 2026 07:49:34) started\n09:00:01.000  [host] Present failed 0x887A0005\n"
            + Banner + "10:00:01.000  [host] Present failed 0x887a0005\n10:00:02.000  [host] neural consumer outcome: feature 18 failed\n10:00:03.000  [host] NeuralUplift=0 (user-set; leaving it alone)";

        var evidence = HostEvidence.Of(text);

        Assert.AreEqual("0x887a0005", evidence.DeviceRemoved.Single().Value);
        Assert.AreEqual("feature 18 failed", evidence.Outcomes.Single().Value);
        Assert.IsFalse(evidence.NeuralUplift.Single().Value);
        Assert.HasCount(1, evidence.Banner);
        Assert.IsFalse(evidence.Blank);
    }

    [TestMethod]
    public void NGXs_copied_block_is_removed_from_the_helpers_log_too()
    {
        var evidence = HostEvidence.Of(Banner + "10:00:01.000  ===== NGX's own log of the failure above =====\n[NGX] frame 4 evaluated\nend of NGX's own log\n10:00:02.000  [host] frame 1 evaluated");

        Assert.AreEqual(1, evidence.Decisive.MostFrames);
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

        Assert.AreEqual(tied, host.TiedTo(feed));
    }

    [TestMethod]
    public void Without_both_clocks_the_logs_cannot_tie_the_helper()
    {
        // Case 482: its excerpt holds no banner, so its first line may be inside the run.
        var noBanner = HostEvidence.Of(EvidenceLogs.Text("482", "host"));
        var feed = FeedEvidence.Of(EvidenceLogs.Text("482", "feed"));
        var banner = HostEvidence.Of(Banner + "10:00:01.000  [host] frame 1 evaluated");

        Assert.IsNull(noBanner.TiedTo(feed));
        Assert.IsNull(banner.TiedTo(FeedEvidence.Of(string.Empty)));
    }
}
