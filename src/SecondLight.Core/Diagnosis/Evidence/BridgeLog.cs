using System.Text.RegularExpressions;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A frame-rate line of the bridge.</summary>
/// <param name="Fps">The frame rate, null when it is not a number.</param>
/// <param name="Unfocused">The line says the window was not in focus.</param>
internal sealed record BridgeRate(double? Fps, bool Unfocused);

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

    /// <summary>model.py:175: the crash block's code is on one of the lines this many after its marker.</summary>
    public const int CrashBlock = 4;

    /// <summary>model.py:117: the launch's first line, <c>&lt;clock&gt;  dlss5-bridge &lt;version&gt; (built ...) attached.</c>, as the version.</summary>
    public static readonly LineKind<string> Attached = LineKind.Of(Reader, "attached", AttachedLine(), line => Text(line, "version"));

    /// <summary>model.py:126: a frame delivered, or the running count, as the number; the report keeps the first and the last.</summary>
    public static readonly LineKind<long> Frame = LineKind.Of(Reader, "frame", FrameLine(), line => LogNumbers.Whole(line.Group("frame") ?? line.Group("count")) ?? 0, LineKeep.FirstAndNewest(1));

    /// <summary>model.py:128: the Vulkan mirror's frames, recorded and not yet delivered, as the number.</summary>
    public static readonly LineKind<long> MirrorFrame = LineKind.Of(Reader, "mirror-frame", MirrorFrameLine(), line => LogNumbers.Whole(line.Group("frame")) ?? 0);

    /// <summary>model.py:135: <c>[bridge] feature ready</c>: the game called DLSS.</summary>
    public static readonly LineKind FeatureReady = LineKind.Of(Reader, "feature-ready", FeatureReadyLine());

    /// <summary>model.py:135: the unload summary counted evaluates.</summary>
    public static readonly LineKind EvaluateCalls = LineKind.Of(Reader, "evaluate-calls", EvaluateCallsLine());

    /// <summary>live.py:69: the bridge counted no call at all.</summary>
    public static readonly LineKind NoCalls = LineKind.Of(Reader, "no-calls", NoCallsLine());

    /// <summary>model.py:139: NGX would not build the game's feature, as the result.</summary>
    public static readonly LineKind<NamedCode> CreateFailed = LineKind.Of(Reader, "create-failed", CreateFailedLine(), Coded);

    /// <summary>model.py:167: <c>[bridge] evaluate failed with result 0x.., name</c>, as the result.</summary>
    public static readonly LineKind<NamedCode> EvaluateFailed = LineKind.Of(Reader, "evaluate-failed", EvaluateFailedLine(), Coded);

    /// <summary>
    /// model.py:143: <c>[bridge] N frames: bridge CPU X ms/frame | frame interval Y ms (Z fps)</c>, <c>WINDOW NOT IN FOCUS</c> after
    /// it; the report keeps the last three.
    /// </summary>
    public static readonly LineKind<BridgeRate> Rate = LineKind.Of(Reader, "rate", RateLine(), RateOf, LineKeep.Last(3));

    /// <summary>model.py:151: BridgeDisable's own line, every way the bridge turns itself off.</summary>
    public static readonly LineKind Stopped = LineKind.Of(Reader, "stopped", StoppedLine());

    /// <summary>model.py:152: <c>[bridge] evaluate raised exception 0x.. -- disabling</c>.</summary>
    public static readonly LineKind EvaluateRaised = LineKind.Of(Reader, "evaluate-raised", EvaluateRaisedLine());

    /// <summary>model.py:153: <c>[synth] the D3D12 evaluate raised exception 0x.. after N delivered frames</c>.</summary>
    public static readonly LineKind SynthRaised = LineKind.Of(Reader, "synth-raised", SynthRaisedLine());

    /// <summary>model.py:157: the optical-flow engine or the private D3D11 device's session stopped.</summary>
    public static readonly LineKind FlowStopped = LineKind.Of(Reader, "flow-stopped", FlowStoppedLine());

    /// <summary>model.py:163: the Vulkan mirror stands down and forwards the game's own DLSS.</summary>
    public static readonly LineKind MirrorRefused = LineKind.Of(Reader, "mirror-refused", MirrorRefusedLine());

    /// <summary>model.py:172: the module that owned the faulting address, as its file name.</summary>
    public static readonly LineKind<string> FaultedIn = LineKind.Of(Reader, "faulted-in", FaultedInLine(), Module);

    /// <summary>model.py:175: the crash handler's block, in the launch it happened in; the report keeps it with its four lines.</summary>
    public static readonly LineKind CrashRecorded = LineKind.Of(Reader, "crash-recorded", CrashRecordedLine(), LineKeep.Block(CrashBlock));

    /// <summary>model.py:177 and live.py:168: an exception code, in the crash block or before a stop, as the code.</summary>
    public static readonly LineKind<string> Exception = LineKind.Of(Reader, "exception", ExceptionLine(), line => Text(line, "code"));

    /// <summary>model.py:178: the crash block's module, as its file name.</summary>
    public static readonly LineKind<string> CrashIn = LineKind.Of(Reader, "crash-in", CrashInLine(), Module);

    /// <summary>live.py:72: the Vulkan mirror saw ReShade's runtime made on D3D12.</summary>
    public static readonly LineKind OnD3d12 = LineKind.Of(Reader, "on-d3d12", OnD3d12Line());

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
    /// run crashed</c> to the first blank line within the next 61 lines, that line included. With no blank line there (the launch
    /// was killed while it reprinted, or the reprint ran longer), to its last reprinted line.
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
        if (end < 0)
        {
            end = start;
            while (end + 1 < lines.Length && Reprinted().IsMatch(lines[end + 1]))
            {
                end++;
            }
        }

        return string.Join('\n', lines[..start].Concat(lines[(end + 1)..]));
    }

    /// <summary>What the bridge's reprint of a previous run's crash starts with.</summary>
    internal const string CarriedCrash = "The previous run crashed";

    /// <summary>A line the previous run wrote, reprinted with this run's clock before its own (live.py:252).</summary>
    [GeneratedRegex(@"^\S+\s+\d\d:\d\d:\d\d\.\d{3}\s", RegexOptions.CultureInvariant)]
    internal static partial Regex Reprinted();

    private static string Text(LogLine line, string group) => line.Group(group) ?? string.Empty;

    private static NamedCode Coded(LogLine line) => new(Text(line, "code"), Text(line, "name"));

    private static string Module(LogLine line) => PathParts.FileName(Text(line, "module").Trim());

    private static BridgeRate RateOf(LogLine line) =>
        new(LogNumbers.Decimal(line.Group("fps")), Text(line, "rest").Contains("WINDOW NOT IN FOCUS", StringComparison.Ordinal));

    [GeneratedRegex(@"^\d\d:\d\d:\d\d\.\d{3}\s+dlss5-bridge (?<version>\S+) \(built [^)]*\) attached\.", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.Multiline)]
    private static partial Regex AttachedLine();

    [GeneratedRegex(@"\[(?:bridge|synth)\] (?:(?:D3D12 |Vulkan )?frame (?<frame>\d{1,18}) delivered|(?<count>\d{1,18}) frames delivered so far\.)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FrameLine();

    [GeneratedRegex(@"\[vkmirror\] frame (?<frame>\d{1,18}) recorded", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MirrorFrameLine();

    [GeneratedRegex(@"\[bridge\] feature ready", RegexOptions.CultureInvariant)]
    private static partial Regex FeatureReadyLine();

    [GeneratedRegex(@"EvaluateFeature calls: [1-9]", RegexOptions.CultureInvariant)]
    private static partial Regex EvaluateCallsLine();

    [GeneratedRegex(@"CreateFeature calls: 0, EvaluateFeature calls: 0\b", RegexOptions.CultureInvariant)]
    private static partial Regex NoCallsLine();

    [GeneratedRegex(@"\[bridge\] CreateFeature failed with result (?<code>0x[0-9A-Fa-f]{8}), (?<name>[^\s,]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateFailedLine();

    [GeneratedRegex(@"\[bridge\] evaluate failed with result (?<code>0x[0-9A-Fa-f]{8}), (?<name>[^\s,]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateFailedLine();

    [GeneratedRegex(@"\[bridge\] (?<frames>\d{1,18}) frames: bridge CPU [\d.,]+ ms/frame \| frame interval [\d.,]+ ms \((?<fps>[\d.,]+) fps\)(?<rest>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RateLine();

    [GeneratedRegex(@"stopped: (?<why>.+?)\. The game renders normally", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex StoppedLine();

    [GeneratedRegex(@"\[bridge\] (?<why>evaluate raised exception (?<code>0x[0-9A-Fa-f]{8})) -- disabling", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluateRaisedLine();

    [GeneratedRegex(@"\[synth\] (?<why>the D3D12 evaluate raised exception (?<code>0x[0-9A-Fa-f]{8})) after (?<frames>\d{1,18}) delivered frames", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SynthRaisedLine();

    [GeneratedRegex(@"\[synth\] (?:optical flow: )?(?<why>the (?:driver's optical flow engine|session on the private D3D11 device) has stopped)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FlowStoppedLine();

    [GeneratedRegex(@"\[vkmirror\] (?<why>.+?)\. The game's own DLSS was forwarded", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MirrorRefusedLine();

    [GeneratedRegex(@"\[(?:bridge|synth)\]\s+it faulted in (?<module>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FaultedInLine();

    [GeneratedRegex(@"### CRASH RECORDED ###", RegexOptions.CultureInvariant)]
    private static partial Regex CrashRecordedLine();

    [GeneratedRegex(@"exception (?<code>0x[0-9A-Fa-f]{8})", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ExceptionLine();

    [GeneratedRegex(@"\bin: (?<module>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CrashInLine();

    [GeneratedRegex(@"\[vkmirror\] ReShade created an effect runtime on D3D12", RegexOptions.CultureInvariant)]
    private static partial Regex OnD3d12Line();
}
