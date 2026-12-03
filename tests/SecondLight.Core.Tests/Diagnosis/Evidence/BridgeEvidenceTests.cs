using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The bridge's log read as evidence: its last launch without the previous run's crash, its frames, its stop, and its tie to ReShade.</summary>
[TestClass]
public sealed class BridgeEvidenceTests
{
    private const string Attached = "13:20:09.511  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.\n";

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Bridge), typeof(EvidenceLogs))]
    public void Every_corpus_bridge_log_reads_without_a_reader_failure(string id)
    {
        LogReading<BridgeEvidence> reading = BridgeLog.Read(LogText.Of(EvidenceLogs.Text(id, "bridge"), DateTimeOffset.UnixEpoch), installed: null);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence?.Version);
    }

    [TestMethod]
    public void A_launch_where_the_game_asked_for_nothing_is_read()
    {
        // Case 1014.
        var evidence = BridgeEvidence.Of(EvidenceLogs.Text("1014", "bridge"));

        Assert.AreEqual("1.4.12", evidence.Version?.Value);
        Assert.IsTrue(evidence.Session.Has(BridgeLog.NoCalls));
        Assert.IsFalse(evidence.Session.Has(BridgeLog.FeatureReady));
        Assert.IsTrue(evidence.Session.Has(BridgeLog.OnD3d12));
        Assert.IsNull(evidence.Stop);
        Assert.IsNull(evidence.Frames);
    }

    [TestMethod]
    public void The_bridge_log_is_tied_to_ReShades_session_by_its_registration()
    {
        // Cases 823 and 862 register the bridge; 1014's ReShade tail holds no registration.
        foreach (string id in (string[])["823", "862"])
        {
            Assert.IsTrue(BridgeEvidence.Of(EvidenceLogs.Text(id, "bridge")).TiedTo(ReshadeEvidence.Of(EvidenceLogs.Text(id, "reshade"))).Tied, id);
        }

        Tie untied = BridgeEvidence.Of(EvidenceLogs.Text("1014", "bridge")).TiedTo(ReshadeEvidence.Of(EvidenceLogs.Text("1014", "reshade")));
        Assert.IsFalse(untied.Tied);
        Assert.IsNotNull(untied.Ours);
        Assert.IsNull(untied.Theirs);
    }

    [TestMethod]
    [DataRow("13:20:14.511", true, DisplayName = "attached 5 s before the registration")]
    [DataRow("13:20:14.512", false, DisplayName = "attached just over 5 s before")]
    [DataRow("13:18:09.511", true, DisplayName = "attached 120 s after")]
    [DataRow("13:18:09.510", false, DisplayName = "attached just over 120 s after")]
    public void The_tie_holds_from_5_s_before_to_120_s_after_the_registration(string registered, bool tied)
    {
        string reshade = registered.Replace('.', ':') + " [ 1] | INFO  | Registered add-on \"DLSS 5 Bridge 1.4.12\" v1.4.12.0 using ReShade API version 18.";

        Assert.AreEqual(tied, BridgeEvidence.Of(Attached).TiedTo(ReshadeEvidence.Of(reshade)).Tied);
    }

    [TestMethod]
    public void The_tie_holds_past_midnight()
    {
        var bridge = BridgeEvidence.Of("00:00:30.000  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.");

        Assert.IsTrue(bridge.TiedTo(ReshadeEvidence.Of("23:59:50:000 [ 1] | INFO  | Registered add-on \"DLSS 5 Bridge 1.4.12\" v1.4.12.0")).Tied);
    }

    [TestMethod]
    public void A_log_with_no_attach_line_holds_no_launch()
    {
        var evidence = BridgeEvidence.Of("13:37:43.124    CreateFeature calls: 0, EvaluateFeature calls: 0");

        Assert.IsNull(evidence.Version);
        Assert.AreEqual(0, evidence.Session.Count);
        Assert.AreEqual(new Tie(false, null, null), evidence.TiedTo(ReshadeEvidence.Of(string.Empty)));
    }

    [TestMethod]
    public void Frames_the_rate_and_a_stop_after_three_failed_evaluates_are_read()
    {
        string text = "13:00:00.000  dlss5-bridge 1.4.11 (built Aug 1 2026 10:00:00) attached.\n" + Attached + """
            13:20:10.000  [bridge] feature ready: 2560x1440
            13:20:10.100  [bridge] frame 1 delivered (2560x1440)
            13:20:20.000  [bridge] 600 frames: bridge CPU 0,41 ms/frame | frame interval 16,67 ms (60,0 fps)  WINDOW NOT IN FOCUS
            13:20:20.001  [bridge] 600 frames delivered so far.
            13:20:21.000  [bridge] evaluate failed with result 0xBAD00001, NVSDK_NGX_Result_FAIL_Denied,
            13:20:21.100  [bridge] evaluate failed with result 0xBAD00002, NVSDK_NGX_Result_FAIL_Other
            13:20:21.200  [bridge] stopped: evaluate. The game renders normally.
            """;

        var evidence = BridgeEvidence.Of(text);

        Assert.AreEqual("1.4.12", evidence.Version?.Value);
        Assert.AreEqual(600, evidence.Frames?.Value);
        StringAssert.Contains(evidence.Frames?.Line.Text, "600 frames delivered so far", StringComparison.Ordinal);
        StringAssert.Contains(evidence.FirstDelivered?.Text, "frame 1 delivered", StringComparison.Ordinal);
        Assert.AreEqual(new BridgeRate(60.0, Unfocused: true), evidence.Rate?.Value);
        StringAssert.Contains(evidence.Rate?.Line.Text, "600 frames: bridge CPU", StringComparison.Ordinal);
        BridgeStop stop = evidence.Stop!;
        Assert.AreEqual(BridgeStopKind.Stopped, stop.Kind);
        Assert.AreEqual("evaluate", stop.Why);
        Assert.IsTrue(stop.RepeatedFailure);
        Assert.AreEqual(new NamedCode("0xBAD00002", "NVSDK_NGX_Result_FAIL_Other"), stop.LastFailure?.Value);
        Assert.AreEqual("bridge", stop.Path);
        CollectionAssert.AreEqual((string[])["NVSDK_NGX_Result_FAIL_Denied", "NVSDK_NGX_Result_FAIL_Other"], evidence.Failed.Select(failure => failure.Value.Name).ToArray());
    }

    [TestMethod]
    public void A_crash_block_before_any_stop_is_the_stop_and_names_its_module()
    {
        string text = Attached + """
            13:20:10.100  [bridge] frame 1 delivered (2560x1440)
            13:20:21.000  ### CRASH RECORDED ###
            13:20:21.000    thread 4411
            13:20:21.000    exception 0xC0000005 (access violation)
            13:20:21.000    in: C:\Windows\System32\D3D12Core.dll
            13:20:21.200  stopped: the game crashed. The game renders normally.
            """;

        BridgeStop stop = BridgeEvidence.Of(text).Stop!;

        Assert.AreEqual(BridgeStopKind.Crash, stop.Kind);
        Assert.AreEqual("0xC0000005", stop.Code?.Value);
        StringAssert.Contains(stop.Code?.Line.Text, "exception 0xC0000005 (access violation)", StringComparison.Ordinal);
        Assert.AreEqual("D3D12Core.dll", stop.Module?.Value);
        StringAssert.Contains(stop.Module?.Line.Text, "in: C:", StringComparison.Ordinal);
    }

    [TestMethod]
    public void The_previous_runs_crash_reprinted_at_attach_is_dropped()
    {
        string text = Attached + """
            13:20:09.512  The previous run crashed:
            13:20:09.512  12:00:00.000  ### CRASH RECORDED ###
            13:20:09.512  12:00:00.000    exception 0xC0000409
            13:20:09.512  12:00:00.000    in: C:\Games\X\old.dll

            13:20:10.100  [bridge] frame 1 delivered (2560x1440)
            13:20:11.000  13:00:00.000    exception 0xC0000417 written twice
            13:20:12.000  stopped: the overlay closed it. The game renders normally.
            """;

        var evidence = BridgeEvidence.Of(text);

        Assert.AreEqual(BridgeStopKind.Stopped, evidence.Stop?.Kind);
        Assert.IsNull(evidence.Stop?.Code);
        Assert.IsFalse(evidence.Session.Lines.Any(line => line.Text.Contains("0xC0000409", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void A_reprint_with_no_blank_line_after_it_is_dropped_up_to_its_last_reprinted_line()
    {
        const string text = "a\n13:20:09.512  The previous run crashed:\n13:20:09.512  12:00:00.000  ### CRASH RECORDED ###\nb";

        Assert.AreEqual("a\nb", BridgeLog.WithoutCarriedCrash(text));
    }

    [TestMethod]
    public void A_launch_killed_in_the_middle_of_its_reprint_has_no_crash_of_its_own()
    {
        string text = Attached + """
            13:20:09.512  The previous run crashed:
            13:20:09.512  12:00:00.000  ### CRASH RECORDED ###
            13:20:09.512  12:00:00.000    exception 0xC0000409
            """;

        var evidence = BridgeEvidence.Of(text);

        Assert.IsNull(evidence.Stop);
        Assert.IsFalse(evidence.Session.Lines.Any(line => line.Text.Contains("0xC0000409", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void A_reprint_longer_than_the_blank_line_window_is_dropped_whole()
    {
        string reprint = string.Concat(Enumerable.Range(0, 70).Select(at => $"13:20:09.512  12:00:00.000    frame {at} of the previous run\n"));
        string text = Attached + "13:20:09.512  The previous run crashed:\n13:20:09.512  12:00:00.000  ### CRASH RECORDED ###\n13:20:09.512  12:00:00.000    exception 0xC0000409\n"
            + reprint + "\n13:20:12.000  stopped: the overlay closed it. The game renders normally.";

        var evidence = BridgeEvidence.Of(text);

        Assert.AreEqual(BridgeStopKind.Stopped, evidence.Stop?.Kind);
        Assert.IsNull(evidence.Stop?.Code);
        Assert.IsFalse(evidence.Session.Lines.Any(line => line.Text.Contains("0xC0000409", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void A_reprinted_crash_block_left_in_the_launch_is_not_its_crash()
    {
        string text = Attached + """
            13:20:10.100  [bridge] frame 1 delivered (2560x1440)
            13:20:11.000  12:00:00.000  ### CRASH RECORDED ###
            13:20:11.000  12:00:00.000    exception 0xC0000409
            13:20:11.000  12:00:00.000    in: C:\Games\X\old.dll
            """;

        Assert.IsNull(BridgeEvidence.Of(text).Stop);
    }

    [TestMethod]
    public void An_exception_this_launch_wrote_before_the_stop_is_its_code()
    {
        string text = Attached + "13:20:11.000  [bridge]   exception 0xC0000005 in the evaluate\n13:20:12.000  stopped: the evaluate failed. The game renders normally.";

        Assert.AreEqual("0xC0000005", BridgeEvidence.Of(text).Stop?.Code?.Value);
    }

    [TestMethod]
    public void The_synthetic_paths_stop_counts_its_frames_and_a_fault_after_it_names_the_module()
    {
        string text = Attached + """
            13:20:10.100  [synth] D3D12 frame 1 delivered (2560x1440)
            13:20:21.200  [synth] the D3D12 evaluate raised exception 0xC0000005 after 1200 delivered frames
            13:20:21.201  [synth]   it faulted in C:\Windows\System32\nvngx_dlssnr.dll
            """;

        var evidence = BridgeEvidence.Of(text);
        BridgeStop stop = evidence.Stop!;

        Assert.AreEqual(1200, evidence.Frames?.Value);
        Assert.AreSame(stop.Line, evidence.Frames?.Line);
        Assert.AreEqual(BridgeStopKind.SynthRaised, stop.Kind);
        Assert.AreEqual("synth", stop.Path);
        Assert.AreEqual("0xC0000005", stop.Code?.Value);
        Assert.AreEqual(new Fact<string>("nvngx_dlssnr.dll", evidence.Session.Last(BridgeLog.FaultedIn)!.Line), stop.Module);
    }

    [TestMethod]
    public void Without_BridgeDisables_line_the_first_other_stop_counts()
    {
        string text = Attached + """
            13:20:10.100  [vkmirror] frame 40 recorded (2560x1440)
            13:20:21.000  [bridge]   it faulted in C:\Windows\System32\D3D12Core.dll
            13:20:21.200  [synth] optical flow: the driver's optical flow engine has stopped
            13:20:21.300  [vkmirror] the swap chain cannot be imported. The game's own DLSS was forwarded
            13:20:21.400  [bridge] evaluate raised exception 0xC0000005 -- disabling
            """;

        var evidence = BridgeEvidence.Of(text);

        Assert.AreEqual(BridgeStopKind.FlowStopped, evidence.Stop?.Kind);
        Assert.AreEqual("the driver's optical flow engine has stopped", evidence.Stop?.Why);
        Assert.AreEqual("D3D12Core.dll", evidence.Stop?.Module?.Value);
        Assert.AreEqual(40, evidence.Recorded?.Value);
        StringAssert.Contains(evidence.Recorded?.Line.Text, "frame 40 recorded", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("[vkmirror] the swap chain cannot be imported. The game's own DLSS was forwarded", "MirrorRefused", "vkmirror")]
    [DataRow("[bridge] evaluate raised exception 0xC0000005 -- disabling", "EvaluateRaised", "bridge")]
    [DataRow("stopped: a resource build failed -- the results are named above --. The game renders normally", "Stopped", "bridge")]
    public void Each_stop_says_its_kind_and_path(string line, string kind, string path)
    {
        BridgeStop stop = BridgeEvidence.Of(Attached + "13:20:21.000  " + line).Stop!;

        Assert.AreEqual(Enum.Parse<BridgeStopKind>(kind), stop.Kind);
        Assert.AreEqual(path, stop.Path);
        Assert.DoesNotContain("results are named", stop.Why, StringComparison.Ordinal);
    }

    [TestMethod]
    public void NGXs_refusal_to_build_the_feature_is_read()
    {
        var evidence = BridgeEvidence.Of(Attached + "13:20:10.000  [bridge] CreateFeature failed with result 0xBAD00005, NVSDK_NGX_Result_FAIL_FeatureNotSupported,\n13:30:00.000    CreateFeature calls: 1, EvaluateFeature calls: 0");

        Assert.AreEqual("NVSDK_NGX_Result_FAIL_FeatureNotSupported", evidence.Refused?.Value.Name);
        Assert.IsFalse(evidence.Session.Has(BridgeLog.NoCalls));
    }
}
