using System.Text.RegularExpressions;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A frame-rate line of the feed: <c>N frames: feed CPU X ms/frame ... (Y fps)</c>.</summary>
/// <param name="Frames">The frames the line counts.</param>
/// <param name="CpuMilliseconds">The feed's CPU time per frame, null when it is not a number.</param>
/// <param name="Fps">The frame rate, null when it is not a number.</param>
/// <param name="ToHelper">The line counts a pipe write: the frames went to the 64-bit helper.</param>
internal sealed record FeedRate(long Frames, double? CpuMilliseconds, double? Fps, bool ToHelper);

/// <summary>A fault's stack by module, innermost first.</summary>
/// <param name="Crash">A crash's stack (<c>crash stack</c>), else an evaluate fault's (<c>evaluate fault stack</c>).</param>
/// <param name="Modules">The modules' file names, innermost first.</param>
internal sealed record FaultStack(bool Crash, IReadOnlyList<string> Modules);

/// <summary>A crash or exception the add-on's handler recorded: <c>### CRASH RECORDED ###  exception 0x.. at .. in &lt;module&gt;; this add-on was last doing: &lt;step&gt;</c>.</summary>
/// <param name="Code">The exception code.</param>
/// <param name="Module">The file name of the module the address lies in, or null when the line names none.</param>
/// <param name="LastDoing">What the add-on was last doing, or null when the line does not say.</param>
internal sealed record CrashRecord(string Code, string? Module, string? LastDoing);

/// <summary>A result code with its name: <c>0xBAD00005 (NVSDK_NGX_Result_FAIL_...)</c>.</summary>
/// <param name="Code">The code as written.</param>
/// <param name="Name">The name beside it, empty when it has none.</param>
internal sealed record NamedCode(string Code, string Name);

/// <summary>
/// The lines the decisive part of the diagnosis weighs (diagnosis.md, "The order evidence is weighed in", step 9) from the feed
/// log, the helper's log and ReShade's alike: the feed's add-on and the helper write them in their own logs, and an add-on's voice
/// carries them into ReShade.log. Written once; each of the three readers declares them under its own name, an instance of this
/// class, so a fact keeps the log it came from (<c>feed.stopped</c>, <c>host.stopped</c>, <c>reshade.stopped</c>).
/// </summary>
internal sealed partial class DecisiveKinds
{
    // Step 9 weighs the first match of each kind; the report also keeps the newest.
    private static readonly LineKeep _firstAndLast = LineKeep.FirstAndNewest(1);

    /// <summary>The decisive kinds as <paramref name="reader"/> declares them.</summary>
    public DecisiveKinds(string reader)
    {
        // The counter only rises within a session, so its last line holds the most frames as well.
        FrameDelivered = LineKind.Of(reader, "frame-delivered", FrameDeliveredLine(), line => LogNumbers.Whole(line.Group("frame")) ?? 0, _firstAndLast);
        FirstFrameFed = LineKind.Of(reader, "first-frame-fed", FirstFrameFedLine(), _firstAndLast);
        FeedRate = LineKind.Of(reader, "feed-rate", FeedRateLine(), Rate, LineKeep.FirstAndNewest(3));
        FeatureReady = LineKind.Of(reader, "feature-ready", FeatureReadyLine(), line => PixelSize.Parse(line.Group("size")), _firstAndLast);
        FaultStack = LineKind.Of(reader, "fault-stack", FaultStackLine(), Stack, _firstAndLast);
        CrashRecorded = LineKind.Of(reader, "crash-recorded", CrashRecordedLine(), Crash, _firstAndLast);
        CrashDump = LineKind.Of(reader, "crash-dump", CrashDumpLine(), line => line.Group("path") ?? string.Empty, _firstAndLast);
        EvaluateRaised = LineKind.Of(reader, "evaluate-raised", EvaluateRaisedLine(), Code, _firstAndLast);
        CreateFeatureRaised = LineKind.Of(reader, "create-feature-raised", CreateFeatureRaisedLine(), Code, _firstAndLast);
        InitResult = LineKind.Of(reader, "init-result", InitResultLine(), line => new NamedCode(Code(line), line.Group("name") ?? string.Empty), _firstAndLast);
        NotInProcess = LineKind.Of(reader, "not-in-process", NotInProcessLine(), _firstAndLast);
        StandsDown = LineKind.Of(reader, "stands-down", StandsDownLine(), _firstAndLast);
        Stopped = LineKind.Of(reader, "stopped", StoppedLine(), line => (line.Group("reason") ?? string.Empty).Trim().TrimEnd('.'), _firstAndLast);
        OldCompiler = LineKind.Of(reader, "old-compiler", OldCompilerLine(), _firstAndLast);
        FramePacer = LineKind.Of(reader, "frame-pacer", FramePacerLine(), line => (line.Group("what") ?? string.Empty).Trim(), _firstAndLast);
        NgxAvailable = LineKind.Of(reader, "ngx-available", NgxAvailableLine(), line => line.Group("on") == "1", _firstAndLast);
        NgxInitialised = LineKind.Of(reader, "ngx-initialised", NgxInitialisedLine(), _firstAndLast);
        ResourceBuildFailed = LineKind.Of(reader, "resource-build-failed", ResourceBuildFailedLine(), _firstAndLast);
        InvalidRedist = LineKind.Of(reader, "invalid-redist", InvalidRedistLine(), _firstAndLast);
        All =
        [
            FrameDelivered, FirstFrameFed, FeedRate, FeatureReady, FaultStack, CrashRecorded, CrashDump, EvaluateRaised, CreateFeatureRaised,
            InitResult, NotInProcess, StandsDown, Stopped, OldCompiler, FramePacer, NgxAvailable, NgxInitialised, ResourceBuildFailed, InvalidRedist,
        ];
    }

    /// <summary>chain.py:2032 and 2250: a frame the feed delivered, or the helper evaluated, as its number.</summary>
    public LineKind<long> FrameDelivered { get; }

    /// <summary>chain.py:1363: the 32-bit feed's first frame shipped to the helper.</summary>
    public LineKind FirstFrameFed { get; }

    /// <summary>chain.py:2033 and helper.py:287: <c>N frames: feed CPU X ms/frame ... (Y fps)</c>; the report keeps the first and the last three.</summary>
    public LineKind<FeedRate> FeedRate { get; }

    /// <summary>chain.py:2031: <c>feature ready[: WxH]</c>, as the size when it gives one.</summary>
    public LineKind<PixelSize?> FeatureReady { get; }

    /// <summary>evidence.py:287: <c>crash|evaluate fault stack, by module (innermost first): a &lt;- b</c>.</summary>
    public LineKind<FaultStack> FaultStack { get; }

    /// <summary>chain.py:1878 and 1895: the handler's <c>### CRASH|EXCEPTION RECORDED ###</c> line.</summary>
    public LineKind<CrashRecord> CrashRecorded { get; }

    /// <summary>chain.py:1883: <c>crash dump written: &lt;path&gt; --</c>, as the path.</summary>
    public LineKind<string> CrashDump { get; }

    /// <summary>chain.py:1798: <c>evaluate raised 0x..</c>, as the code.</summary>
    public LineKind<string> EvaluateRaised { get; }

    /// <summary>chain.py:2030: <c>CreateFeature raised exception 0x..</c>, as the code.</summary>
    public LineKind<string> CreateFeatureRaised { get; }

    /// <summary>chain.py:2174: <c>SuperSampling.FeatureInitResult 0x.. (name)</c>.</summary>
    public LineKind<NamedCode> InitResult { get; }

    /// <summary>chain.py:2179: <c>would not set DLSS up inside this game's process</c>.</summary>
    public LineKind NotInProcess { get; }

    /// <summary>chain.py:2151: <c>dlss5-feed.addon64 stands down</c>.</summary>
    public LineKind StandsDown { get; }

    /// <summary>chain.py:2255: <c>stopped: &lt;reason&gt;</c>, as the reason.</summary>
    public LineKind<string> Stopped { get; }

    /// <summary>chain.py:2042: a <c>d3dcompiler_47.dll</c> older than Shader Model 5.1.</summary>
    public LineKind OldCompiler { get; }

    /// <summary>chain.py:1857: <c>an external frame pacer is presenting this swapchain: ...</c>, as what follows.</summary>
    public LineKind<string> FramePacer { get; }

    /// <summary>chain.py:2049: <c>SuperSampling.Available=0|1</c>, as whether it is 1.</summary>
    public LineKind<bool> NgxAvailable { get; }

    /// <summary>chain.py:2047: an NGX call that answered 0x00000001.</summary>
    public LineKind NgxInitialised { get; }

    /// <summary>chain.py:2304: <c>failure: resource build</c>.</summary>
    public LineKind ResourceBuildFailed { get; }

    /// <summary>chain.py:717: the D3D12 redistributable the game asks for is not on the machine.</summary>
    public LineKind InvalidRedist { get; }

    /// <summary>Every decisive kind of the reader.</summary>
    public IReadOnlyList<LineKind> All { get; }

    /// <summary>The kind that says a runtime reached the add-on, as <paramref name="reader"/> (the feed or the helper) declares it (chain.py:2453).</summary>
    public static LineKind GotRuntime(string reader) => LineKind.Of(reader, "got-runtime", GotRuntimeLine());

    private static string Code(LogLine line) => line.Group("code") ?? string.Empty;

    private static FeedRate Rate(LogLine line) =>
        new(LogNumbers.Whole(line.Group("frames")) ?? 0, LogNumbers.Decimal(line.Group("cpu")), LogNumbers.Decimal(line.Group("fps")), line.Text.Contains("pipe write", StringComparison.Ordinal));

    private static FaultStack Stack(LogLine line) =>
        new(line.Group("kind") == "crash", [.. (line.Group("chain") ?? string.Empty).Split("<-", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(PathParts.FileName)]);

    private static CrashRecord Crash(LogLine line) => new(Code(line), line.Group("module") is { } module ? PathParts.FileName(module.Trim()) : null, line.Group("doing")?.Trim());

    [GeneratedRegex(@"\bframe (?<frame>\d{1,18}) (?:delivered|evaluated)\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FrameDeliveredLine();

    [GeneratedRegex(@"first frame fed", RegexOptions.CultureInvariant)]
    private static partial Regex FirstFrameFedLine();

    // "pipe write" in it when the frames go to the helper.
    [GeneratedRegex(@"(?<frames>\d{1,18}) frames: feed CPU (?<cpu>[\d.,]+) ms/frame.*?\((?<fps>[\d.,]+) fps\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FeedRateLine();

    [GeneratedRegex(@"feature ready(?:[:\s]\s*(?<size>\d+x\d+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FeatureReadyLine();

    [GeneratedRegex(@"(?<kind>crash|evaluate fault) stack, by module \(innermost first\):\s*(?<chain>\S.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FaultStackLine();

    [GeneratedRegex(@"### (?:CRASH|EXCEPTION) RECORDED ###\s+exception (?<code>0x[0-9A-Fa-f]+)(?:[^;]*? at [0-9A-Fa-f]+ in (?<module>[^;]+?);)?(?:.*?last doing: (?<doing>.+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashRecordedLine();

    [GeneratedRegex(@"crash dump written: (?<path>.+?)\s+--", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashDumpLine();

    // The spelling without "exception" (the feed's "evaluate raised exception 0x.. (caught ...)" is not it).
    [GeneratedRegex(@"evaluate raised (?<code>0x[0-9A-Fa-f]{8})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateRaisedLine();

    [GeneratedRegex(@"CreateFeature raised exception (?<code>0x[0-9A-Fa-f]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateFeatureRaisedLine();

    [GeneratedRegex(@"SuperSampling\.FeatureInitResult:? (?<code>0x[0-9A-Fa-f]{8}) \((?<name>[^)]*)\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex InitResultLine();

    [GeneratedRegex(@"would not set DLSS up inside this game's process", RegexOptions.CultureInvariant)]
    private static partial Regex NotInProcessLine();

    [GeneratedRegex(@"dlss5-feed\.addon64 stands down", RegexOptions.CultureInvariant)]
    private static partial Regex StandsDownLine();

    // The reason runs to " -- " or the line's end.
    [GeneratedRegex(@"\bstopped: (?<reason>.+?)(?: -- .*)?$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex StoppedLine();

    [GeneratedRegex(@"is too old for Shader Model 5\.1|rejects cs_5_1|unrecognized compiler target 'cs_5_1'", RegexOptions.CultureInvariant)]
    private static partial Regex OldCompilerLine();

    // The hook line that only says it counts presents "to detect an external frame pacer" is not it.
    [GeneratedRegex(@"an external frame pacer is presenting this swapchain:\s*(?<what>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FramePacerLine();

    [GeneratedRegex(@"SuperSampling\.Available=(?<on>[01])", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NgxAvailableLine();

    // Read on one line.
    [GeneratedRegex(@"NVSDK_NGX.*-> 0x00000001\b", RegexOptions.CultureInvariant)]
    private static partial Regex NgxInitialisedLine();

    [GeneratedRegex(@"failure: resource build", RegexOptions.CultureInvariant)]
    private static partial Regex ResourceBuildFailedLine();

    [GeneratedRegex(@"D3D12CreateDevice failed (?:with error code )?0x887e0003", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex InvalidRedistLine();

    // model.py:316: a line only a runtime that reached the add-on writes.
    [GeneratedRegex(@"effect runtime|runtime \w+ initialis|effects:|technique|building:|feature ready|session ready|frame \d+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex GotRuntimeLine();
}
