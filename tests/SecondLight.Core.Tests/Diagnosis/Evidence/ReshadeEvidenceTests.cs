using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>ReShade's log read as evidence: its last session, the add-ons, the API, the voices and the add-ons' own runs.</summary>
[TestClass]
public sealed class ReshadeEvidenceTests
{
    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Reshade), typeof(EvidenceLogs))]
    public void Every_corpus_ReShade_log_reads_without_a_reader_failure(string id)
    {
        LogReading<ReshadeEvidence> reading = ReshadeLog.Read(LogText.Of(EvidenceLogs.Text(id, "reshade"), DateTimeOffset.UnixEpoch), installed: null);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

    [TestMethod]
    public void The_feeds_stop_said_through_its_voice_reads_as_a_decisive_line_of_ReShade()
    {
        // Case 017: the feed's "stopped:" reached ReShade.log under its name.
        var evidence = ReshadeEvidence.Of(EvidenceLogs.Text("017", "reshade"));

        Fact<string> stop = evidence.Session.Facts(ReshadeLog.Decisive.Stopped).Single();
        Assert.AreEqual("reshade.stopped", stop.Line.Kind.Name);
        StringAssert.StartsWith(stop.Value, "the DLSS evaluate crashed", StringComparison.Ordinal);
        Assert.AreEqual(new TimeSpan(0, 22, 23, 52, 628), stop.Line.Clock);
    }

    [TestMethod]
    public void The_add_ons_hooks_and_voices_of_a_session_are_read()
    {
        // Case 017.
        var evidence = ReshadeEvidence.Of(EvidenceLogs.Text("017", "reshade"));

        SessionLines session = evidence.Session;
        IReadOnlyList<Fact<AddOn>> addOns = session.Facts(ReshadeLog.AddOnRegistered);
        CollectionAssert.AreEqual((string[])["DLSS 5 Feed 0.13.1-beta.1", "DLSS 5 Neural Rendering"], addOns.Select(addOn => addOn.Value.Name).ToArray());
        Assert.AreEqual("0.13.1.0", addOns[0].Value.Version);
        CollectionAssert.AreEqual((string[])["NVSDK_NGX_D3D12_EvaluateFeature_C", "NVSDK_NGX_D3D12_EvaluateFeature_C"], session.Facts(ReshadeLog.HookFailed).Select(hook => hook.Value).ToArray());
        Assert.Contains(new AddOnVoice("DLSS 5 Neural Rendering", "ERROR"), session.Facts(ReshadeLog.Voice).Select(voice => voice.Value));
        Assert.HasCount(1, session.Of(ReshadeLog.CreateSwapChain));
        Assert.IsFalse(session.Has(ReshadeLog.D3d9Device));
        Assert.AreNotEqual(0, session.Count);
        Assert.AreEqual(new TimeSpan(0, 22, 23, 44, 561), session.First(ReshadeLog.Stamped)?.Clock);
        Assert.AreEqual(new TimeSpan(0, 22, 23, 52, 801), session.Last(ReshadeLog.Stamped)?.Clock);
    }

    [TestMethod]
    public void Only_the_last_session_is_read_and_a_tail_without_its_start_is_read_whole()
    {
        const string text = """
            10:00:00:000 [  1] | INFO  | Initializing crosire's ReShade version '6.4.1' (64-bit)
            10:00:01:000 [  1] | INFO  | Registered add-on "Old" v1.0
            11:00:00:000 [  2] | INFO  | Initializing crosire's ReShade version '6.4.1' (64-bit)
            11:00:01:000 [  2] | INFO  | Registered add-on "New" v2.0
            """;

        var whole = ReshadeEvidence.Of(text);
        var cut = ReshadeEvidence.Of(text.Split('\n')[3]);

        Assert.AreEqual("New", whole.Session.Facts(ReshadeLog.AddOnRegistered).Single().Value.Name);
        Assert.HasCount(1, whole.Session.Of(ReshadeLog.Started));
        Assert.AreEqual("New", cut.Session.Facts(ReshadeLog.AddOnRegistered).Single().Value.Name);
        Assert.IsFalse(cut.Session.Has(ReshadeLog.Started));
    }

    [TestMethod]
    public void A_log_of_white_space_is_blank() => Assert.AreEqual(0, ReshadeEvidence.Of(" \n\t\n").Session.Count);

    [TestMethod]
    public void A_shader_failure_names_its_file_or_the_start_of_what_it_says()
    {
        // Case 024, then a line that names no file.
        var evidence = ReshadeEvidence.Of(EvidenceLogs.Text("024", "reshade") + "\n14:08:05:000 [ 1] | ERROR | Failed to load the effect cache");

        IReadOnlyList<Fact<ShaderFailure>> failures = evidence.Session.Facts(ReshadeLog.ShaderFailed);
        Assert.AreEqual(new ShaderFailure(Compile: true, "DLSS5_Feed.fx"), failures[0].Value);
        Assert.AreEqual(new ShaderFailure(Compile: false, "the effect cache"), failures[^1].Value);
    }

    [TestMethod]
    public void A_proxy_d3d9_dll_and_a_d3d9_device_are_read_with_the_proxy_path_as_written()
    {
        const string text = """
            09:00:00:000 [ 100] | INFO  | Initializing crosire's ReShade version '6.4.1' (32-bit) loaded from 'F:\Games\Assassin's Creed\d3d9.dll' into 'F:\Games\Assassin's Creed\ac.exe' ...
            09:00:01:000 [ 100] | INFO  | Redirecting Direct3DCreate9(SDKVersion = 0x20) ...
            09:00:02:000 [ 100] | INFO  | Exiting ...
            """;

        var evidence = ReshadeEvidence.Of(text);

        Assert.AreEqual(@"F:\Games\Assassin's Creed\d3d9.dll", evidence.Session.Facts(ReshadeLog.ProxyLoaded).Single().Value);
        Assert.HasCount(1, evidence.Session.Of(ReshadeLog.D3d9Device));
        Assert.HasCount(1, evidence.Session.Of(ReshadeLog.Exiting));
        Assert.IsFalse(evidence.Session.Has(ReshadeLog.CreateSwapChain));
    }

    [TestMethod]
    public void The_bridges_last_registration_gives_the_clock_the_bridge_log_is_tied_to()
    {
        // Case 823: two registrations, the last counts.
        var evidence = ReshadeEvidence.Of(EvidenceLogs.Text("823", "reshade"));

        Assert.AreEqual(new TimeSpan(0, 0, 29, 55, 84), evidence.BridgeRegistered?.Clock);
        Assert.IsNull(ReshadeEvidence.Of(EvidenceLogs.Text("017", "reshade")).BridgeRegistered);
    }

    [TestMethod]
    public void Neural_upstreams_run_is_read_from_its_NRPRE_lines()
    {
        // Case 390's settings and hooks, then the lines routes.py reads, spelled from it.
        string text = EvidenceLogs.Text("390", "reshade") + """

            21:27:05:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] CreateFeature id=18 -> res=0xBAD00005
            21:27:05:001 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] 2b: snippet route
            21:27:10:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] HB #3 finalvalid=1 erfail=0 grfail=2 passthru=0 net=1920x1080 net=2560x1440
            21:27:10:001 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] DIAG tick=600 run=598 skip=2
            21:27:10:002 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] eval feat=18 render_subrect=1280x720 in=1280x720 Output=2560x1440
            21:27:20:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] resetting state (new device)
            """;

        var evidence = ReshadeEvidence.Of(text);
        SessionLines session = evidence.Session;

        Assert.IsTrue(session.Facts(UpstreamLines.Settings).Single().Value);
        Assert.HasCount(4, session.Of(UpstreamLines.Hook));
        Assert.AreEqual("0xBAD00005", session.Facts(UpstreamLines.Create).Single().Value);
        Assert.HasCount(1, session.Of(UpstreamLines.SnippetRoute));
        Assert.AreEqual("2", session.Facts(UpstreamLines.Heartbeat).Single().Value["grfail"]);
        Assert.AreEqual("2560x1440", session.Facts(UpstreamLines.Heartbeat).Single().Value["net"]);
        Assert.AreEqual((598L, 2L), session.Facts(UpstreamLines.Tick).Single().Value);
        Assert.AreEqual((new PixelSize(1280, 720), new PixelSize(2560, 1440)), session.Facts(UpstreamLines.Evaluation).Single().Value);
        StringAssert.Contains(evidence.EndedOnReset?.Text, "resetting state (new device)", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(10, session.Of(UpstreamLines.Said).Count);
    }

    [TestMethod]
    public void A_reset_followed_by_an_orderly_shutdown_or_on_the_way_out_is_not_where_upstream_ended()
    {
        const string reset = "21:27:20:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] resetting state (swapchain recreated)\n";

        Assert.IsNull(ReshadeEvidence.Of(reset + "21:27:21:000 [ 2612] | INFO  | Exiting ...").EndedOnReset);
        Assert.IsNotNull(ReshadeEvidence.Of(reset).EndedOnReset);
        Assert.IsNull(ReshadeEvidence.Of(reset + "21:27:21:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] HB #4 finalvalid=1").EndedOnReset);
        Assert.IsNull(ReshadeEvidence.Of("21:27:20:000 [ 2612] | INFO  | [DLSS5 NR Pre-Upscale] [NRPRE] resetting state (device destroyed)").EndedOnReset);
        Assert.IsNull(ReshadeEvidence.Of(string.Empty).EndedOnReset);
    }

    [TestMethod]
    public void GITC_Uplifts_run_is_read()
    {
        // No corpus log carries Uplift; spelled from routes.py:934-1050.
        const string text = """
            10:00:00:000 [ 100] | INFO  | [Uplift] Uplift 1.2.0 (32-bit) registered (ReShade API 18)
            10:00:00:001 [ 100] | WARN  | [Uplift] warning: OptiScaler is loaded and runs NR too
            10:00:00:002 [ 100] | INFO  | [Uplift] NVIDIA's DLSS loaded nvngx_dlssnr.dll from the game's folder
            10:00:00:003 [ 100] | ERROR | [Uplift] nvngx_dlssnr.dll not found next to the add-on
            10:00:00:004 [ 100] | ERROR | [Uplift] Uplift's 64-bit helper stopped
            10:00:00:005 [ 100] | ERROR | [Uplift] Uplift could not start on this GPU
            10:00:00:006 [ 100] | INFO  | [Uplift] NR ran on the game's frame (1920x1080)
            10:00:00:007 [ 100] | INFO  | [Uplift] Enabled set to 0 in ReShade.ini
            """;

        SessionLines session = ReshadeEvidence.Of(text).Session;

        Assert.AreEqual(("1.2.0", true), session.Facts(UpliftLines.Registration).Single().Value);
        Assert.AreEqual("OptiScaler", session.Facts(UpliftLines.OtherNrLoaded).Single().Value);
        Assert.HasCount(1, session.Of(UpliftLines.GameNgxLoaded));
        Assert.HasCount(1, session.Of(UpliftLines.NoRuntime));
        Assert.HasCount(1, session.Of(UpliftLines.Helper));
        Assert.HasCount(1, session.Of(UpliftLines.NotStarted));
        Assert.AreEqual("1920x1080", session.Facts(UpliftLines.NrRan).Single().Value);
        Assert.AreEqual("0", session.Facts(UpliftLines.Enabled).Single().Value);
        Assert.HasCount(8, session.Of(UpliftLines.Named));
    }
}
