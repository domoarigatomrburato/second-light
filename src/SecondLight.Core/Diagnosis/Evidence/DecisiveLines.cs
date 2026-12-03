using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The lines the decisive part of the diagnosis weighs (diagnosis.md, "The order evidence is weighed in", step 9) from the feed
/// log, the helper's log and ReShade's alike: the feed's add-on and the helper write them in their own logs, and an add-on's voice
/// carries them into ReShade.log. Written once; each of the three readers declares them under its own name, so a fact keeps the
/// log it came from (<c>feed.stopped</c>, <c>host.stopped</c>, <c>reshade.stopped</c>).
/// </summary>
internal static partial class DecisiveLines
{
    public const string FrameDelivered = "frame-delivered";
    public const string FirstFrameFed = "first-frame-fed";
    public const string FeedRate = "feed-rate";
    public const string FeatureReady = "feature-ready";
    public const string FaultStack = "fault-stack";
    public const string CrashRecorded = "crash-recorded";
    public const string CrashDump = "crash-dump";
    public const string EvaluateRaised = "evaluate-raised";
    public const string CreateFeatureRaised = "create-feature-raised";
    public const string InitResult = "init-result";
    public const string NotInProcess = "not-in-process";
    public const string StandsDown = "stands-down";
    public const string Stopped = "stopped";
    public const string OldCompiler = "old-compiler";
    public const string FramePacer = "frame-pacer";
    public const string NgxAvailable = "ngx-available";
    public const string NgxInitialised = "ngx-initialised";
    public const string ResourceBuildFailed = "resource-build-failed";
    public const string InvalidRedist = "invalid-redist";

    /// <summary>Whether a runtime reached the add-on: the feed and the helper only (chain.py:2453).</summary>
    public const string GotRuntime = "got-runtime";

    private static readonly (string Name, Regex Pattern)[] _decisive =
    [
        (FrameDelivered, FrameDeliveredLine()),
        (FirstFrameFed, FirstFrameFedLine()),
        (FeedRate, FeedRateLine()),
        (FeatureReady, FeatureReadyLine()),
        (FaultStack, FaultStackLine()),
        (CrashRecorded, CrashRecordedLine()),
        (CrashDump, CrashDumpLine()),
        (EvaluateRaised, EvaluateRaisedLine()),
        (CreateFeatureRaised, CreateFeatureRaisedLine()),
        (InitResult, InitResultLine()),
        (NotInProcess, NotInProcessLine()),
        (StandsDown, StandsDownLine()),
        (Stopped, StoppedLine()),
        (OldCompiler, OldCompilerLine()),
        (FramePacer, FramePacerLine()),
        (NgxAvailable, NgxAvailableLine()),
        (NgxInitialised, NgxInitialisedLine()),
        (ResourceBuildFailed, ResourceBuildFailedLine()),
        (InvalidRedist, InvalidRedistLine()),
    ];

    /// <summary>The decisive kinds as <paramref name="reader"/> declares them.</summary>
    public static IReadOnlyList<LineKind> For(string reader) => [.. _decisive.Select(kind => new LineKind($"{reader}.{kind.Name}", reader, kind.Pattern))];

    /// <summary>The kind that says a runtime reached the add-on, as <paramref name="reader"/> (the feed or the helper) declares it.</summary>
    public static LineKind GotRuntimeFor(string reader) => new($"{reader}.{GotRuntime}", reader, GotRuntimeLine());

    /// <summary>The kind's name without its reader: <c>stopped</c> for <c>feed.stopped</c>.</summary>
    public static string Local(LineKind kind) => kind.Name[(kind.Reader.Length + 1)..];

    // chain.py:2032 and 2250: a frame the feed delivered, or the helper evaluated.
    [GeneratedRegex(@"\bframe (?<frame>\d{1,18}) (?:delivered|evaluated)\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FrameDeliveredLine();

    // chain.py:1363: the 32-bit feed's first frame shipped to the helper.
    [GeneratedRegex(@"first frame fed", RegexOptions.CultureInvariant)]
    private static partial Regex FirstFrameFedLine();

    // chain.py:2033 and helper.py:287: "N frames: feed CPU X ms/frame ... (Y fps)", with "pipe write" when the frames go to the helper.
    [GeneratedRegex(@"(?<frames>\d{1,18}) frames: feed CPU (?<cpu>[\d.,]+) ms/frame.*?\((?<fps>[\d.,]+) fps\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FeedRateLine();

    // chain.py:2031.
    [GeneratedRegex(@"feature ready(?:[:\s]\s*(?<size>\d+x\d+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FeatureReadyLine();

    // evidence.py:287: "crash|evaluate fault stack, by module (innermost first): a <- b <- c".
    [GeneratedRegex(@"(?<kind>crash|evaluate fault) stack, by module \(innermost first\):\s*(?<chain>\S.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FaultStackLine();

    // chain.py:1878 and 1895.
    [GeneratedRegex(@"### (?:CRASH|EXCEPTION) RECORDED ###\s+exception (?<code>0x[0-9A-Fa-f]+)(?:[^;]*? at [0-9A-Fa-f]+ in (?<module>[^;]+?);)?(?:.*?last doing: (?<doing>.+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashRecordedLine();

    // chain.py:1883.
    [GeneratedRegex(@"crash dump written: (?<path>.+?)\s+--", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashDumpLine();

    // chain.py:1798: the spelling without "exception" (the feed's "evaluate raised exception 0x.. (caught ...)" is not it).
    [GeneratedRegex(@"evaluate raised (?<code>0x[0-9A-Fa-f]{8})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateRaisedLine();

    // chain.py:2030.
    [GeneratedRegex(@"CreateFeature raised exception (?<code>0x[0-9A-Fa-f]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateFeatureRaisedLine();

    // chain.py:2174.
    [GeneratedRegex(@"SuperSampling\.FeatureInitResult:? (?<code>0x[0-9A-Fa-f]{8}) \((?<name>[^)]*)\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex InitResultLine();

    // chain.py:2179.
    [GeneratedRegex(@"would not set DLSS up inside this game's process", RegexOptions.CultureInvariant)]
    private static partial Regex NotInProcessLine();

    // chain.py:2151.
    [GeneratedRegex(@"dlss5-feed\.addon64 stands down", RegexOptions.CultureInvariant)]
    private static partial Regex StandsDownLine();

    // chain.py:2255: the reason runs to " -- " or the line's end.
    [GeneratedRegex(@"\bstopped: (?<reason>.+?)(?: -- .*)?$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex StoppedLine();

    // chain.py:2042: a d3dcompiler_47.dll older than Shader Model 5.1.
    [GeneratedRegex(@"is too old for Shader Model 5\.1|rejects cs_5_1|unrecognized compiler target 'cs_5_1'", RegexOptions.CultureInvariant)]
    private static partial Regex OldCompilerLine();

    // chain.py:1857; the hook line that only says it counts presents "to detect an external frame pacer" is not it.
    [GeneratedRegex(@"an external frame pacer is presenting this swapchain:\s*(?<what>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FramePacerLine();

    // chain.py:2049.
    [GeneratedRegex(@"SuperSampling\.Available=(?<on>[01])", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NgxAvailableLine();

    // chain.py:2047, read on one line: an NGX call that answered 0x00000001.
    [GeneratedRegex(@"NVSDK_NGX.*-> 0x00000001\b", RegexOptions.CultureInvariant)]
    private static partial Regex NgxInitialisedLine();

    // chain.py:2304.
    [GeneratedRegex(@"failure: resource build", RegexOptions.CultureInvariant)]
    private static partial Regex ResourceBuildFailedLine();

    // chain.py:717: the D3D12 redistributable the game asks for is not on the machine.
    [GeneratedRegex(@"D3D12CreateDevice failed (?:with error code )?0x887e0003", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex InvalidRedistLine();

    // model.py:316: a line only a runtime that reached the add-on writes.
    [GeneratedRegex(@"effect runtime|runtime \w+ initialis|effects:|technique|building:|feature ready|session ready|frame \d+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex GotRuntimeLine();
}
