using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The bridge add-on's log, <c>dlss5-bridge.log</c> beside the exe (diagnosis.md, "Every log and file the tool reads"): its head and
/// tail, from its last <c>attached.</c> line, without the previous run's crash it reprints at attach, read as the kinds below. Every
/// pattern is a format string of the released add-on (model.py:111). It describes this launch only when its clock ties it to
/// ReShade's session (<see cref="BridgeEvidence.TiedTo"/>).
/// </summary>
internal static partial class BridgeLog
{
    public const string Reader = "bridge";

    /// <summary>The log's file name, beside the exe.</summary>
    public const string FileName = "dlss5-bridge.log";

    public static readonly LineKind Attached = Kind("attached", AttachedLine());
    public static readonly LineKind Frame = Kind("frame", FrameLine());
    public static readonly LineKind MirrorFrame = Kind("mirror-frame", MirrorFrameLine());
    public static readonly LineKind FeatureReady = Kind("feature-ready", FeatureReadyLine());
    public static readonly LineKind EvaluateCalls = Kind("evaluate-calls", EvaluateCallsLine());
    public static readonly LineKind NoCalls = Kind("no-calls", NoCallsLine());
    public static readonly LineKind CreateFailed = Kind("create-failed", CreateFailedLine());
    public static readonly LineKind EvaluateFailed = Kind("evaluate-failed", EvaluateFailedLine());
    public static readonly LineKind Rate = Kind("rate", RateLine());
    public static readonly LineKind Stopped = Kind("stopped", StoppedLine());
    public static readonly LineKind EvaluateRaised = Kind("evaluate-raised", EvaluateRaisedLine());
    public static readonly LineKind SynthRaised = Kind("synth-raised", SynthRaisedLine());
    public static readonly LineKind FlowStopped = Kind("flow-stopped", FlowStoppedLine());
    public static readonly LineKind MirrorRefused = Kind("mirror-refused", MirrorRefusedLine());
    public static readonly LineKind FaultedIn = Kind("faulted-in", FaultedInLine());
    public static readonly LineKind CrashRecorded = Kind("crash-recorded", CrashRecordedLine());
    public static readonly LineKind Exception = Kind("exception", ExceptionLine());
    public static readonly LineKind CrashIn = Kind("crash-in", CrashInLine());
    public static readonly LineKind OnD3d12 = Kind("on-d3d12", OnD3d12Line());

    /// <summary>The kinds the reader declares.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        Attached, Frame, MirrorFrame, FeatureReady, EvaluateCalls, NoCalls, CreateFailed, EvaluateFailed, Rate, Stopped, EvaluateRaised,
        SynthRaised, FlowStopped, MirrorRefused, FaultedIn, CrashRecorded, Exception, CrashIn, OnD3d12,
    ];

    /// <summary>The kinds after which the bridge delivers nothing more, each giving its reason (model.py:150).</summary>
    public static IReadOnlyList<LineKind> Stops { get; } = [Stopped, EvaluateRaised, SynthRaised, FlowStopped, MirrorRefused];

    /// <summary>The log beside the exe in <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<BridgeEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.ReadBridge(Path.Join(gameFolder, FileName)), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<BridgeEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, BridgeEvidence.Of);

    /// <summary>
    /// The last launch in <paramref name="text"/>, from its last <c>attached.</c> line, without the previous run's crash; null when
    /// no line says the bridge attached.
    /// </summary>
    public static string? Session(string text)
    {
        Match? last = AttachedLine().Matches(text).LastOrDefault();
        return last is null ? null : WithoutCarriedCrash(text[last.Index..]);
    }

    /// <summary>
    /// <paramref name="text"/> without the crash the bridge reprints at attach (live.py:226): from the line holding <c>The previous
    /// run crashed</c> to the first blank line within the next 61 lines, that line included. Unchanged when no blank line ends it.
    /// </summary>
    public static string WithoutCarriedCrash(string text)
    {
        string[] lines = text.Split('\n');
        int start = Array.FindIndex(lines, line => line.Contains(CarriedCrash, StringComparison.Ordinal));
        if (start < 0)
        {
            return text;
        }

        int end = Enumerable.Range(start + 1, Math.Max(0, Math.Min(lines.Length - 1, start + 62) - start - 1)).FirstOrDefault(at => string.IsNullOrWhiteSpace(lines[at]), -1);
        return end < 0 ? text : string.Join('\n', lines[..start].Concat(lines[(end + 1)..]));
    }

    /// <summary>What the bridge's reprint of a previous run's crash starts with.</summary>
    internal const string CarriedCrash = "The previous run crashed";

    /// <summary>A line the previous run wrote, reprinted with this run's clock before its own (live.py:252).</summary>
    [GeneratedRegex(@"^\S+\s+\d\d:\d\d:\d\d\.\d{3}\s", RegexOptions.CultureInvariant)]
    internal static partial Regex Reprinted();

    private static LineKind Kind(string name, Regex pattern) => new($"{Reader}.{name}", Reader, pattern);

    // model.py:117: the launch's first line, "<clock>  dlss5-bridge <version> (built ...) attached.".
    [GeneratedRegex(@"^\d\d:\d\d:\d\d\.\d{3}\s+dlss5-bridge (?<version>\S+) \(built [^)]*\) attached\.", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.Multiline)]
    private static partial Regex AttachedLine();

    // model.py:126: a frame delivered, or the running count.
    [GeneratedRegex(@"\[(?:bridge|synth)\] (?:(?:D3D12 |Vulkan )?frame (?<frame>\d{1,18}) delivered|(?<count>\d{1,18}) frames delivered so far\.)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FrameLine();

    // model.py:128: the Vulkan mirror's frames, recorded and not yet delivered.
    [GeneratedRegex(@"\[vkmirror\] frame (?<frame>\d{1,18}) recorded", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MirrorFrameLine();

    // model.py:135.
    [GeneratedRegex(@"\[bridge\] feature ready", RegexOptions.CultureInvariant)]
    private static partial Regex FeatureReadyLine();

    // model.py:135: the unload summary counted evaluates.
    [GeneratedRegex(@"EvaluateFeature calls: [1-9]", RegexOptions.CultureInvariant)]
    private static partial Regex EvaluateCallsLine();

    // live.py:69: the bridge counted no call at all.
    [GeneratedRegex(@"CreateFeature calls: 0, EvaluateFeature calls: 0\b", RegexOptions.CultureInvariant)]
    private static partial Regex NoCallsLine();

    // model.py:139: NGX would not build the game's feature.
    [GeneratedRegex(@"\[bridge\] CreateFeature failed with result (?<code>0x[0-9A-Fa-f]{8}), (?<name>[^\s,]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateFailedLine();

    // model.py:167.
    [GeneratedRegex(@"\[bridge\] evaluate failed with result (?<code>0x[0-9A-Fa-f]{8}), (?<name>[^\s,]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateFailedLine();

    // model.py:143: "[bridge] N frames: bridge CPU X ms/frame | frame interval Y ms (Z fps)", "WINDOW NOT IN FOCUS" after it.
    [GeneratedRegex(@"\[bridge\] (?<frames>\d{1,18}) frames: bridge CPU [\d.,]+ ms/frame \| frame interval [\d.,]+ ms \((?<fps>[\d.,]+) fps\)(?<rest>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RateLine();

    // model.py:151: BridgeDisable's own line, every way the bridge turns itself off.
    [GeneratedRegex(@"stopped: (?<why>.+?)\. The game renders normally", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex StoppedLine();

    // model.py:152.
    [GeneratedRegex(@"\[bridge\] (?<why>evaluate raised exception (?<code>0x[0-9A-Fa-f]{8})) -- disabling", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateRaisedLine();

    // model.py:153.
    [GeneratedRegex(@"\[synth\] (?<why>the D3D12 evaluate raised exception (?<code>0x[0-9A-Fa-f]{8})) after (?<frames>\d{1,18}) delivered frames", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SynthRaisedLine();

    // model.py:157.
    [GeneratedRegex(@"\[synth\] (?:optical flow: )?(?<why>the (?:driver's optical flow engine|session on the private D3D11 device) has stopped)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FlowStoppedLine();

    // model.py:163: the Vulkan mirror stands down and forwards the game's own DLSS.
    [GeneratedRegex(@"\[vkmirror\] (?<why>.+?)\. The game's own DLSS was forwarded", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MirrorRefusedLine();

    // model.py:172: the module that owned the faulting address.
    [GeneratedRegex(@"\[(?:bridge|synth)\]\s+it faulted in (?<module>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FaultedInLine();

    // model.py:175: the crash handler's block, in the launch it happened in.
    [GeneratedRegex(@"### CRASH RECORDED ###", RegexOptions.CultureInvariant)]
    private static partial Regex CrashRecordedLine();

    // model.py:177 and live.py:168: an exception code, in the crash block or before a stop.
    [GeneratedRegex(@"exception (?<code>0x[0-9A-Fa-f]{8})", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ExceptionLine();

    // model.py:178: the crash block's module.
    [GeneratedRegex(@"\bin: (?<module>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashInLine();

    // live.py:72.
    [GeneratedRegex(@"\[vkmirror\] ReShade created an effect runtime on D3D12", RegexOptions.CultureInvariant)]
    private static partial Regex OnD3d12Line();
}
