using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The feed log read as evidence: its last session without NGX's block, the shader, the vectors, the helper and the decisive lines.</summary>
[TestClass]
public sealed class FeedEvidenceTests
{
    [TestMethod]
    public void Every_corpus_feed_log_reads_without_a_reader_failure()
    {
        foreach ((string id, string text) in EvidenceLogs.All("feed"))
        {
            LogReading<FeedEvidence> reading = FeedLog.Read(LogText.Of(text, DateTimeOffset.UnixEpoch), installed: null);

            Assert.IsNull(reading.Failure, id);
            Assert.IsNotNull(reading.Evidence, id);
        }
    }

    [TestMethod]
    public void A_crash_the_handler_recorded_is_read_with_its_code_module_and_last_step()
    {
        // Case 017.
        var evidence = FeedEvidence.Of(EvidenceLogs.Text("017", "feed"));

        CrashRecord crash = evidence.Decisive.Crashes.Single();
        Assert.AreEqual("0xE06D7363", crash.Code);
        Assert.AreEqual("KERNELBASE.dll", crash.Module);
        StringAssert.StartsWith(crash.LastDoing, "running the D3D12 evaluate", StringComparison.Ordinal);
        Assert.AreEqual(new PixelSize(1920, 1080), evidence.Decisive.FeatureReady.Single().Value);
    }

    [TestMethod]
    public void A_fault_stack_names_its_modules_innermost_first_and_a_dump_its_path()
    {
        // Cases 030 and 101.
        FaultStack stack = FeedEvidence.Of(EvidenceLogs.Text("030", "feed")).Decisive.Stacks[0];
        Fact<string> dump = FeedEvidence.Of(EvidenceLogs.Text("101", "feed")).Decisive.Dumps.Single();

        Assert.IsFalse(stack.Crash);
        CollectionAssert.AreEqual((string[])["D3D12Core.dll", "nvngx_dlssnr.dll", "_nvngx.dll", "renodx-dlss5.addon64"], stack.Modules.Take(4).ToArray());
        Assert.AreEqual(@"F:\Gry\Need For Speed III (Modern Bundle)\dlss5-feed-crash.dmp", dump.Value);
    }

    [TestMethod]
    public void A_crash_record_without_its_module_or_step_says_so()
    {
        var evidence = FeedEvidence.Of("10:00:00.000  ### EXCEPTION RECORDED ###  exception 0xC0000005 (reading address 0)\n10:00:00.001  [feed] crash stack, by module (innermost first): C:\\Games\\X\\x.exe <- KERNEL32.DLL");

        Assert.IsNull(evidence.Decisive.Crashes.Single().Module);
        Assert.IsNull(evidence.Decisive.Crashes.Single().LastDoing);
        Assert.IsTrue(evidence.Decisive.Stacks.Single().Crash);
        Assert.AreEqual("x.exe", evidence.Decisive.Stacks.Single().Modules[0]);
    }

    [TestMethod]
    public void Frames_rates_and_the_stop_after_the_last_frame_are_read_with_decimal_commas()
    {
        const string text = """
            10:00:00.000  dlss5-feed 1.17.0 commit 03710dd (built Sep 27 2026 06:30:24) attached.
            10:00:00.100  stopped: an earlier stop. The game renders normally.
            10:00:01.000  [feed] frame 1 delivered (2560x1440 at 75% -> 2560x1440, reset=0)
            10:00:11.000  [feed] 600 frames: feed CPU 2,46 ms/frame | frame interval 7,06 ms (141,7 fps) | feed CPU is 35% of the frame
            10:00:12.000  [feed] frame 1800 delivered (2560x1440 at 75% -> 2560x1440, reset=0)
            10:00:13.000  stopped: the DLSS evaluate crashed (the add-on may be incompatible). The game renders normally -- see above.
            """;

        var evidence = FeedEvidence.Of(text);

        Assert.AreEqual(1800, evidence.Decisive.MostFrames);
        Assert.AreEqual(600, evidence.Decisive.Rates.Single().Frames);
        Assert.AreEqual(2.46, evidence.Decisive.Rates.Single().CpuMilliseconds);
        Assert.AreEqual(141.7, evidence.Decisive.Rates.Single().Fps);
        Assert.IsFalse(evidence.Decisive.Rates.Single().ToHelper);
        Assert.AreEqual("the DLSS evaluate crashed (the add-on may be incompatible). The game renders normally", evidence.StopAfterLastFrame?.Value);
        Assert.HasCount(2, evidence.Decisive.Stops);
        Assert.AreEqual(("dlss5-feed", "1.17.0"), evidence.Attached.Single().Value);
    }

    [TestMethod]
    public void A_stop_before_the_last_frame_is_not_the_stop_after_it_and_with_no_frame_any_stop_is()
    {
        Assert.IsNull(FeedEvidence.Of("10:00:00.000  stopped: early.\n10:00:01.000  [feed] frame 1 delivered").StopAfterLastFrame);
        Assert.AreEqual("early", FeedEvidence.Of("10:00:00.000  stopped: early.").StopAfterLastFrame?.Value);
    }

    [TestMethod]
    public void The_32_bit_feeds_frames_to_the_helper_are_read()
    {
        // Case 482.
        var evidence = FeedEvidence.Of(EvidenceLogs.Text("482", "feed"));

        Assert.IsTrue(evidence.Decisive.Rates.Any(rate => rate.ToHelper));
        Assert.HasCount(1, evidence.Decisive.FirstFrameFed);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 34, 841), evidence.HostSpawned[^1].Clock);
        Assert.AreEqual(new TimeSpan(0, 1, 20, 49, 889), evidence.HostLost.Single().Clock);
    }

    [TestMethod]
    public void Only_the_last_attach_starts_the_session_and_attached_again_does_not()
    {
        // Case 348: "attached AGAIN" is not a session of its own.
        const string text = """
            09:00:00.000  dlss5-feed 1.0.0 (built Aug 1 2026 10:00:00) attached.
            09:00:01.000  [feed] building: 1280x720 backbuffer
            10:00:00.000  dlss5-feed32 1.19.0 commit 3c09eab (built Oct 11 2026 07:49:34) attached; loader notifications unavailable.
            10:00:01.000  [feed] building: 2560x1440 backbuffer
            10:00:02.000  dlss5-feed32 1.19.0 commit 3c09eab (built Oct 11 2026 07:49:34) attached AGAIN in the same process
            10:00:03.000  [feed] building: 2560x1080 backbuffer
            """;

        var evidence = FeedEvidence.Of(text);

        CollectionAssert.AreEqual((string[])["2560x1440", "2560x1080"], evidence.Builds.Select(build => build.Value.ToString()).ToArray());
        Assert.AreEqual(("dlss5-feed32", "1.19.0"), evidence.Attached.Single().Value);
        Assert.IsEmpty(FeedEvidence.Of(EvidenceLogs.Text("348", "feed")).Attached, "348 holds only its attached AGAIN line");
    }

    [TestMethod]
    public void NGXs_copied_block_is_removed_up_to_its_end_line_the_feeds_next_line_or_the_end()
    {
        const string text = """
            10:00:00.000  [feed] building: 1920x1080 backbuffer
            10:00:01.000  ===== NGX's own log of the failure above =====
            [NGX] NVSDK_NGX_D3D12_Init -> 0x00000001
            [NGX] frame 9 evaluated
            ----- End of NGX's own log -----
            10:00:02.000  [feed] building: 2560x1440 backbuffer
            10:00:03.000  ===== NGX's own log of the failure above =====
            [NGX] SuperSampling.Available=0
            10:00:04.000  [feed] building: 3840x2160 backbuffer
            10:00:05.000  ===== NGX's own log of the failure above =====
            [NGX] feature ready: 1x1
            """;

        var evidence = FeedEvidence.Of(text);

        Assert.AreEqual(3, evidence.Builds.Count);
        Assert.IsEmpty(evidence.Decisive.NgxInitialised);
        Assert.IsEmpty(evidence.Decisive.Frames);
        Assert.IsEmpty(evidence.Decisive.NgxAvailable);
        Assert.IsEmpty(evidence.Decisive.FeatureReady);
    }

    [TestMethod]
    public void The_shaders_state_and_a_shader_still_compiling_are_read()
    {
        const string missing = "10:00:00.000  [feed] effects: DLSS5_Feed.fx technique MISSING, ColorInput MISSING";
        const string waiting = "10:00:00.000  [feed] DLSS5_Feed.fx has not resolved yet (ReShade may still be compiling); waiting 10 s before calling it missing";

        var compiling = FeedEvidence.Of(missing + "\n" + waiting);
        var settled = FeedEvidence.Of(missing + "\n" + waiting + "\n10:00:10.000  DLSS5_Feed.fx is not loaded (technique/textures missing)");
        var waitingInCorpus = FeedEvidence.Of(EvidenceLogs.Text("142", "feed"));

        Assert.IsFalse(compiling.Techniques.Single().Value);
        Assert.IsNotNull(compiling.StillCompiling);
        Assert.IsNull(settled.StillCompiling);
        Assert.HasCount(1, settled.NotLoaded);
        Assert.HasCount(1, waitingInCorpus.Unresolved);
        Assert.IsNotNull(waitingInCorpus.StillCompiling, "142 waits after its MISSING line and its log ends compiling");
        Assert.IsNull(FeedEvidence.Of(waiting).StillCompiling);
        Assert.IsTrue(FeedEvidence.Of(EvidenceLogs.Text("045", "feed")).Techniques[^1].Value);
    }

    [TestMethod]
    public void The_motion_vector_provider_and_the_probes_are_read()
    {
        // Cases 917 and 035, then the feeder's own estimator (chain.py:1046) and a flat depth, spelled.
        MvProvider kernel = FeedEvidence.Of(EvidenceLogs.Text("917", "feed")).Providers[^1];
        var probes = FeedEvidence.Of(EvidenceLogs.Text("035", "feed"));
        var own = FeedEvidence.Of("""
            10:00:00.000  [feed] effects: DLSS5_Feed.fx technique found, DLSS5_MV_PROVIDER=5 (built-in) -> DLSS5_Feed.fx's own estimator (nothing to enable)
            10:00:01.000  [feed] Depth probe (4x 32x32, frame 2400): min 0, max 0, mean 0, variance 0, 100% finite  <-- sampled depth is flat
            """);

        Assert.AreEqual(new MvProvider(3, "LumeniteFX Kernel", "Lumenite_Kernel", "enabled", kernel.Line), kernel);
        Assert.AreEqual(29, probes.MvProbes.Single().Value);
        Assert.IsFalse(probes.DepthProbes.Single().Value);
        Assert.IsNull(own.Providers.Single().Technique);
        Assert.IsNull(own.Providers.Single().State);
        Assert.IsTrue(own.DepthProbes.Single().Value);
    }

    [TestMethod]
    public void The_add_on_the_feeder_drives_and_its_engine_tag_are_read()
    {
        // Cases 616 and 074.
        FeedAddOn tagged = FeedEvidence.Of(EvidenceLogs.Text("616", "feed")).AddOns.Single();
        FeedAddOn absent = FeedEvidence.Of(EvidenceLogs.Text("074", "feed")).AddOns.Single();
        FeedAddOn classic = FeedEvidence.Of("10:00:00.000  [feed] DLSS 5 add-on: renodx-dlss5.addon64 v4.1.5 -- classic engine").AddOns.Single();

        Assert.AreEqual(("renodx-dlss5.addon64", "v4.1.5", "v4.6+"), (tagged.File, tagged.Version, tagged.Engine));
        Assert.AreEqual("renodx-dlss5*.addon64", absent.File);
        Assert.IsNull(absent.Version);
        Assert.AreEqual("classic", classic.Engine);
    }

    [TestMethod]
    public void The_helper_the_protocol_and_the_refusals_are_read()
    {
        const string text = """
            10:00:00.000  [feed32] host spawned (pid 1): "C:\Games\X\host64\dlss5-feed-host64.exe" 2
            10:00:01.000  [feed32] the host speaks protocol v10, this add-on v11
            10:00:02.000  [feed] SuperSampling.FeatureInitResult: 0xBAD00005 (NVSDK_NGX_Result_FAIL_FeatureNotSupported)
            10:00:02.001  [feed] SuperSampling.Available=1
            10:00:02.002  [feed] CreateFeature raised exception 0xC0000005
            10:00:02.003  [feed] evaluate raised 0xC0000005 (reading address 0)
            10:00:02.004  [feed] an external frame pacer is presenting this swapchain: 7623 presents against 6098 frames fed
            10:00:02.005  [feed] NGX would not set DLSS up inside this game's process
            10:00:02.006  [feed] dlss5-feed.addon64 stands down
            10:00:02.007  [feed] the game's d3dcompiler_47.dll is too old for Shader Model 5.1
            10:00:02.008  [feed] failure: resource build
            10:00:02.009  [feed] D3D12CreateDevice failed 0x887e0003
            """;

        var evidence = FeedEvidence.Of(text);
        DecisiveEvidence decisive = evidence.Decisive;

        Assert.AreEqual((10, 11), evidence.ProtocolMismatch.Single().Value);
        Assert.AreEqual(("0xBAD00005", "NVSDK_NGX_Result_FAIL_FeatureNotSupported"), (decisive.InitResults.Single().Code, decisive.InitResults.Single().Name));
        Assert.IsTrue(decisive.NgxAvailable.Single().Value);
        Assert.AreEqual("0xC0000005", decisive.CreateFeatureRaised.Single().Value);
        Assert.AreEqual("0xC0000005", decisive.EvaluateRaised.Single().Value);
        Assert.AreEqual("7623 presents against 6098 frames fed", decisive.Pacers.Single().Value);
        Assert.HasCount(1, decisive.NotInProcess);
        Assert.HasCount(1, decisive.StandsDown);
        Assert.HasCount(1, decisive.OldCompiler);
        Assert.HasCount(1, decisive.ResourceBuildFailed);
        Assert.HasCount(1, decisive.InvalidRedist);
        Assert.AreEqual(0, decisive.MostFrames);
    }
}
