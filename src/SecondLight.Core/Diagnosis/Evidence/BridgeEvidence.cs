using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>How the bridge stopped delivering.</summary>
internal enum BridgeStopKind
{
    /// <summary>BridgeDisable's <c>stopped: &lt;why&gt;. The game renders normally</c>.</summary>
    Stopped,

    /// <summary><c>[bridge] evaluate raised exception 0x.. -- disabling</c>.</summary>
    EvaluateRaised,

    /// <summary><c>[synth] the D3D12 evaluate raised exception 0x.. after N delivered frames</c>.</summary>
    SynthRaised,

    /// <summary>The optical-flow engine or the private D3D11 device's session stopped.</summary>
    FlowStopped,

    /// <summary><c>[vkmirror] &lt;why&gt;. The game's own DLSS was forwarded</c>.</summary>
    MirrorRefused,

    /// <summary>The crash handler's <c>### CRASH RECORDED ###</c> block.</summary>
    Crash,
}

/// <summary>Why the bridge delivered nothing more after its last frame.</summary>
/// <param name="Kind">Which line said so.</param>
/// <param name="Why">The reason as the line gives it, without the sentence every stop adds; empty for a crash.</param>
/// <param name="RepeatedFailure">
/// The reason is one of the steps that turn the bridge off after three failures in a row (<c>evaluate</c>, <c>command list</c>,
/// <c>resource build</c>, <c>HDR10 decode</c>).
/// </param>
/// <param name="LastFailure">With a repeated <c>evaluate</c> failure, the last <c>evaluate failed with result</c> before the stop.</param>
/// <param name="Code">
/// The exception code with the line it came from: the stop's own, the crash block's <c>exception</c> line, or the last <c>exception</c>
/// line this launch wrote before the stop; null with none.
/// </param>
/// <param name="Module">The module's file name the fault lay in, from an <c>it faulted in</c> line or the crash block's <c>in:</c>; null with none.</param>
/// <param name="Path">The stop line's tag: <c>bridge</c>, <c>synth</c> or <c>vkmirror</c>.</param>
/// <param name="Frames">The frames the stop line says were delivered, or null.</param>
/// <param name="Line">The line that says it stopped.</param>
internal sealed record BridgeStop(
    BridgeStopKind Kind, string Why, bool RepeatedFailure, Fact<NamedCode>? LastFailure, Fact<string>? Code, Fact<string>? Module, string Path, long? Frames, LogLine Line);

/// <summary>
/// What the bridge's last launch says (diagnosis.md, "Every log and file the tool reads", the bridge log's row; live.py,
/// <c>read_bridge</c>): the launch read as <see cref="BridgeLog.Kinds"/>, and the facts that span its lines, each with the lines it
/// was read from.
/// </summary>
/// <param name="Session">The launch's lines, by kind; none when no line says the bridge attached, and then the log says nothing.</param>
/// <param name="Stop">Why it stopped after its last frame, or null.</param>
internal sealed partial record BridgeEvidence(SessionLines Session, BridgeStop? Stop)
{
    /// <summary>How long before ReShade's registration of the bridge its <c>attached.</c> line may be and still be that session's.</summary>
    public static readonly TimeSpan TieBefore = TimeSpan.FromSeconds(5);

    /// <summary>How long after ReShade's registration of the bridge its <c>attached.</c> line may be.</summary>
    public static readonly TimeSpan TieAfter = TimeSpan.FromSeconds(120);

    // live.py:211: how far after a stop an "it faulted in" line may start and still be the stop's.
    private const int FaultWindow = 600;

    private static readonly string[] _repeatedFailures = ["evaluate", "command list", "resource build", "HDR10 decode"];

    /// <summary>The bridge's build, from the <c>attached.</c> line; null with no launch.</summary>
    public Fact<string>? Version => Session.First(BridgeLog.Attached);

    /// <summary>The highest count of delivered frames the launch carries, the stop's included, with its line; null with none.</summary>
    public Fact<long>? Frames
    {
        get
        {
            Fact<long>? delivered = Session.Facts(BridgeLog.Frame).MaxBy(frame => frame.Value);
            return Stop is { Frames: { } stopped } && stopped > (delivered?.Value ?? 0) ? new Fact<long>(stopped, Stop.Line) : delivered;
        }
    }

    /// <summary>The first <c>frame N delivered</c> line (a running count is not one).</summary>
    public LogLine? FirstDelivered => Session.Of(BridgeLog.Frame).FirstOrDefault(line => line.Group("frame") is not null);

    /// <summary>The highest frame the Vulkan mirror recorded, with its line; null with none.</summary>
    public Fact<long>? Recorded => Session.Facts(BridgeLog.MirrorFrame).MaxBy(frame => frame.Value);

    /// <summary>The last frame-rate line's rate; null with none.</summary>
    public Fact<BridgeRate>? Rate => Session.Last(BridgeLog.Rate);

    /// <summary>NGX's last refusal to build the feature, or null.</summary>
    public Fact<NamedCode>? Refused => Session.Last(BridgeLog.CreateFailed);

    /// <summary>Every <c>evaluate failed with result</c> after the last frame.</summary>
    public IReadOnlyList<Fact<NamedCode>> Failed => [.. Session.Facts(BridgeLog.EvaluateFailed).Where(failed => failed.Line.Number > LastFrameNumber(Session))];

    /// <summary>
    /// Whether this launch is the one <paramref name="reshade"/>'s session describes (diagnosis.md, "What must never happen"): the
    /// <c>attached.</c> line within <see cref="TieBefore"/> before to <see cref="TieAfter"/> after ReShade's last
    /// <c>Registered add-on "DLSS 5 Bridge"</c> line, across midnight; not tied without a clock on both sides.
    /// </summary>
    public Tie TiedTo(ReshadeEvidence reshade)
    {
        ArgumentNullException.ThrowIfNull(reshade);
        return Tie.Of(Version?.Line, reshade.BridgeRegistered, TieBefore, TieAfter);
    }

    /// <summary>The evidence in <paramref name="text"/>, the log's head and tail.</summary>
    public static BridgeEvidence Of(string text)
    {
        string session = BridgeLog.Session(text) ?? string.Empty;
        var lines = SessionLines.Of(session, BridgeLog.Kinds);
        LogLine[] after = [.. lines.Lines.Where(line => line.Number > LastFrameNumber(lines))];
        LogLine? first = FirstStop(after);
        return new BridgeEvidence(lines, CrashStop(after, first) ?? StopIn(lines, after, first, session.Length));
    }

    // The last frame's line, else the attached line: what comes after it is after the last frame.
    private static int LastFrameNumber(SessionLines lines) => (lines.Last(BridgeLog.Frame)?.Line ?? lines.First(BridgeLog.Attached)?.Line)?.Number ?? -1;

    // live.py:181: BridgeDisable's own line wins, else the first other stop.
    private static LogLine? FirstStop(LogLine[] after) =>
        after.FirstOrDefault(line => line.Kind == BridgeLog.Stopped) ?? after.FirstOrDefault(line => BridgeLog.Stops.Contains(line.Kind));

    // live.py:187: a crash block of this launch's after the last frame, ahead of every other stop, is the stop itself.
    private static BridgeStop? CrashStop(LogLine[] after, LogLine? first)
    {
        LogLine? marker = after.FirstOrDefault(line => line.Kind == BridgeLog.CrashRecorded && Own(line.Text) && CrashCode(after, line) is not null);
        if (marker is null || (first is not null && first.Number < marker.Number))
        {
            return null;
        }

        LogLine code = CrashCode(after, marker)!;
        LogLine? module = after.FirstOrDefault(line => line.Kind == BridgeLog.CrashIn && line.Number == code.Number + 1);
        return new BridgeStop(BridgeStopKind.Crash, string.Empty, false, null, BridgeLog.Exception.Fact(code), module is null ? null : BridgeLog.CrashIn.Fact(module), "bridge", null, marker);
    }

    // live.py:160 to 220: the stop after the last frame, read off its line.
    private static BridgeStop? StopIn(SessionLines lines, LogLine[] after, LogLine? first, int length)
    {
        if (first is null)
        {
            return null;
        }

        string why = Cleaned(first.Group("why") ?? string.Empty);
        bool repeated = first.Kind == BridgeLog.Stopped && _repeatedFailures.Contains(why, StringComparer.Ordinal);
        LogLine[] before = [.. after.Where(line => line.Number < first.Number)];
        return new BridgeStop(
            KindOf(first.Kind),
            why,
            repeated,
            repeated && why == "evaluate" ? LastEvaluateFailure(before) : null,
            first.Group("code") is { } code ? new Fact<string>(code, first) : LastOwnCode(before),
            FaultModule(lines, after, first, length),
            PathOf(first),
            LogNumbers.Whole(first.Group("frames")),
            first);
    }

    private static Fact<NamedCode>? LastEvaluateFailure(LogLine[] before) =>
        before.Where(line => line.Kind == BridgeLog.EvaluateFailed).Select(BridgeLog.EvaluateFailed.Fact).LastOrDefault();

    private static string PathOf(LogLine stop) => Tag().Match(stop.Text) is { Success: true } tag ? tag.Groups["tag"].Value : "bridge";

    // live.py:168: the last exception code this launch wrote itself before the stop.
    private static Fact<string>? LastOwnCode(LogLine[] before) =>
        before.Where(line => line.Kind == BridgeLog.Exception && Own(line.Text)).Select(BridgeLog.Exception.Fact).LastOrDefault();

    // live.py:211: the last "it faulted in" before the stop, else one within 600 characters after it.
    private static Fact<string>? FaultModule(SessionLines lines, LogLine[] after, LogLine stop, int length)
    {
        int end = Start(lines, stop) + stop.Match.Length;
        LogLine[] owners = [.. after.Where(line => line.Kind == BridgeLog.FaultedIn)];
        LogLine? owner = owners.LastOrDefault(line => line.Number < stop.Number)
            ?? owners.FirstOrDefault(line => line.Number >= stop.Number && Start(lines, line) >= end && Start(lines, line) + line.Match.Length <= Math.Min(length, end + FaultWindow));
        return owner is null ? null : BridgeLog.FaultedIn.Fact(owner);
    }

    // Where the kind's match starts in the session.
    private static int Start(SessionLines lines, LogLine line) => lines.Offset(line) + line.Match.Index;

    // model.py:175: the code on one of the lines after the block's marker; a reprinted code is the previous run's.
    private static LogLine? CrashCode(LogLine[] after, LogLine marker) =>
        after.FirstOrDefault(line => line.Kind == BridgeLog.Exception && Own(line.Text) && line.Number > marker.Number && line.Number <= marker.Number + BridgeLog.CrashBlock);

    private static BridgeStopKind KindOf(LineKind kind) =>
        kind == BridgeLog.Stopped ? BridgeStopKind.Stopped
        : kind == BridgeLog.EvaluateRaised ? BridgeStopKind.EvaluateRaised
        : kind == BridgeLog.SynthRaised ? BridgeStopKind.SynthRaised
        : kind == BridgeLog.FlowStopped ? BridgeStopKind.FlowStopped
        : BridgeStopKind.MirrorRefused;

    // live.py:196: the words every stop of a failed resource adds.
    private static string Cleaned(string why) => CleanedWords().Replace(why, string.Empty).Trim().TrimEnd('.');

    private static bool Own(string line) => !BridgeLog.Reprinted().IsMatch(line) && !line.Contains(BridgeLog.CarriedCrash, StringComparison.Ordinal);

    [GeneratedRegex(@" -- the results are named above --|;? the lines above say why", RegexOptions.CultureInvariant)]
    private static partial Regex CleanedWords();

    [GeneratedRegex(@"\[(?<tag>bridge|synth|vkmirror)\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Tag();
}
