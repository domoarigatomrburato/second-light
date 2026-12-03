using System.Globalization;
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
/// <param name="Code">The exception code: the stop's own, the crash's, or the last this launch wrote before the stop; null with none.</param>
/// <param name="Module">The module's file name the fault lay in (<c>it faulted in</c>, or the crash block's <c>in:</c>); null with none.</param>
/// <param name="Path">The stop line's tag: <c>bridge</c>, <c>synth</c> or <c>vkmirror</c>.</param>
/// <param name="Frames">The frames the stop line says were delivered, or null.</param>
/// <param name="Line">The line that says it stopped.</param>
internal sealed record BridgeStop(BridgeStopKind Kind, string Why, bool RepeatedFailure, NamedCode? LastFailure, string? Code, string? Module, string Path, long? Frames, LogLine Line);

/// <summary>
/// What the bridge's last launch says (diagnosis.md, "Every log and file the tool reads", the bridge log's row; live.py,
/// <c>read_bridge</c>).
/// </summary>
/// <param name="Lines">Every line of the launch read as the reader's kinds, in order; empty with no launch.</param>
/// <param name="Attached">The <c>attached.</c> line, or null when the log holds no launch: then it says nothing.</param>
/// <param name="Version">The bridge's build, from that line.</param>
/// <param name="Frames">The highest count of delivered frames the log carries, the stop's included.</param>
/// <param name="FirstDelivered">The first <c>frame N delivered</c> line.</param>
/// <param name="Recorded">The highest frame the Vulkan mirror recorded.</param>
/// <param name="Fps">The frame rate of the last frame-rate line, null with none or when it is not a number.</param>
/// <param name="Unfocused">The last frame-rate line says the window was not in focus.</param>
/// <param name="RateLine">The last frame-rate line.</param>
/// <param name="Stop">Why it stopped after its last frame, or null.</param>
/// <param name="Called">The game called DLSS in this launch: a feature built or refused, an evaluate failed or counted, a mirror frame.</param>
/// <param name="AskedNone">The bridge counted no call at all, and nothing says the game called.</param>
/// <param name="OnD3d12">The Vulkan mirror saw ReShade's runtime made on D3D12.</param>
/// <param name="Refused">NGX's last refusal to build the feature, or null.</param>
/// <param name="Failed">Every <c>evaluate failed with result</c> after the last frame.</param>
internal sealed partial record BridgeEvidence(
    IReadOnlyList<LogLine> Lines,
    LogLine? Attached,
    string Version,
    long Frames,
    LogLine? FirstDelivered,
    long Recorded,
    double? Fps,
    bool Unfocused,
    LogLine? RateLine,
    BridgeStop? Stop,
    bool Called,
    bool AskedNone,
    bool OnD3d12,
    NamedCode? Refused,
    IReadOnlyList<NamedCode> Failed)
{
    /// <summary>How long before ReShade's registration of the bridge its <c>attached.</c> line may be and still be that session's.</summary>
    public static readonly TimeSpan TieBefore = TimeSpan.FromSeconds(5);

    /// <summary>How long after ReShade's registration of the bridge its <c>attached.</c> line may be.</summary>
    public static readonly TimeSpan TieAfter = TimeSpan.FromSeconds(120);

    private static readonly string[] _repeatedFailures = ["evaluate", "command list", "resource build", "HDR10 decode"];

    // model.py:133: the lines that say the game called DLSS in this launch.
    private static readonly LineKind[] _calls = [BridgeLog.FeatureReady, BridgeLog.EvaluateCalls, BridgeLog.CreateFailed, BridgeLog.EvaluateFailed, BridgeLog.MirrorFrame];

    /// <summary>
    /// Whether this launch is the one <paramref name="reshade"/>'s session describes (diagnosis.md, "What must never happen"): the
    /// <c>attached.</c> line within <see cref="TieBefore"/> before to <see cref="TieAfter"/> after ReShade's last
    /// <c>Registered add-on "DLSS 5 Bridge"</c> line, across midnight. False when either clock is missing: nothing ties them.
    /// </summary>
    public bool TiedTo(ReshadeEvidence reshade)
    {
        ArgumentNullException.ThrowIfNull(reshade);
        return Attached?.Clock is { } attached && reshade.BridgeRegistered is { } registered && LogClock.Tied(attached, registered, TieBefore, TieAfter);
    }

    /// <summary>The evidence in <paramref name="text"/>, the log's head and tail.</summary>
    public static BridgeEvidence Of(string text)
    {
        string? session = BridgeLog.Session(text);
        if (session is null)
        {
            return new BridgeEvidence([], null, string.Empty, 0, null, 0, null, false, null, null, false, false, false, null, []);
        }

        Row[] rows = Rows(session);
        Row attached = rows.First(row => row.Line.Kind == BridgeLog.Attached);
        Row[] frames = Of(rows, BridgeLog.Frame);
        Row[] after = [.. rows.Where(row => row.Number > (frames.Length > 0 ? frames[^1].Number : attached.Number))];
        Row? first = FirstStop(after);
        BridgeStop? stop = CrashStop(after, first) ?? StopIn(after, first, session);
        Row? rate = Of(rows, BridgeLog.Rate).LastOrDefault();
        bool called = rows.Any(row => _calls.Contains(row.Line.Kind));
        return new BridgeEvidence(
            [.. rows.Select(row => row.Line)],
            attached.Line,
            attached.Line.Match.Groups["version"].Value,
            Math.Max(Delivered(frames), stop?.Frames ?? 0),
            frames.FirstOrDefault(row => row.Line.Match.Groups["frame"].Success)?.Line,
            Of(rows, BridgeLog.MirrorFrame).Select(row => Whole(row.Line.Match.Groups["frame"])).DefaultIfEmpty(0).Max(),
            RateOf(rate),
            UnfocusedIn(rate),
            rate?.Line,
            stop,
            called,
            !called && rows.Any(row => row.Line.Kind == BridgeLog.NoCalls),
            rows.Any(row => row.Line.Kind == BridgeLog.OnD3d12),
            Of(rows, BridgeLog.CreateFailed).Select(row => Coded(row.Line)).LastOrDefault(),
            [.. Of(after, BridgeLog.EvaluateFailed).Select(row => Coded(row.Line))]);
    }

    private static double? RateOf(Row? rate) => rate is null ? null : LogNumbers.Decimal(rate.Line.Match.Groups["fps"].Value);

    private static bool UnfocusedIn(Row? rate) => rate is not null && rate.Line.Match.Groups["rest"].Value.Contains("WINDOW NOT IN FOCUS", StringComparison.Ordinal);

    // live.py:181: BridgeDisable's own line wins, else the first other stop.
    private static Row? FirstStop(Row[] after) => Of(after, BridgeLog.Stopped).FirstOrDefault() ?? after.FirstOrDefault(row => BridgeLog.Stops.Contains(row.Line.Kind));

    // The highest frame number or running count.
    private static long Delivered(Row[] frames) =>
        frames.Select(row => Whole(row.Line.Match.Groups["frame"].Success ? row.Line.Match.Groups["frame"] : row.Line.Match.Groups["count"])).DefaultIfEmpty(0).Max();

    // live.py:187: a crash block after the last frame, ahead of every other stop, is the stop itself.
    private static BridgeStop? CrashStop(Row[] after, Row? first)
    {
        Row? marker = Of(after, BridgeLog.CrashRecorded).FirstOrDefault(row => CrashCode(after, row) is not null);
        if (marker is null || (first is not null && first.Number < marker.Number))
        {
            return null;
        }

        Row code = CrashCode(after, marker)!;
        Row? module = Of(after, BridgeLog.CrashIn).FirstOrDefault(row => row.Number == code.Number + 1);
        string? file = module is null ? null : DecisiveEvidence.FileName(module.Line.Match.Groups["module"].Value);
        return new BridgeStop(BridgeStopKind.Crash, string.Empty, false, null, code.Line.Match.Groups["code"].Value, file, "bridge", null, marker.Line);
    }

    // live.py:160 to 220: the stop after the last frame, read off its line.
    private static BridgeStop? StopIn(Row[] after, Row? first, string session)
    {
        if (first is null)
        {
            return null;
        }

        Match match = first.Line.Match;
        string why = Cleaned(match.Groups["why"].Value);
        bool repeated = first.Line.Kind == BridgeLog.Stopped && _repeatedFailures.Contains(why, StringComparer.Ordinal);
        Row[] before = [.. after.Where(row => row.Number < first.Number)];
        Match tag = Tag().Match(first.Line.Text);
        return new BridgeStop(
            KindOf(first.Line.Kind),
            why,
            repeated,
            repeated && why == "evaluate" ? Of(before, BridgeLog.EvaluateFailed).Select(row => Coded(row.Line)).LastOrDefault() : null,
            match.Groups["code"].Success ? match.Groups["code"].Value : LastOwnCode(before),
            FaultModule(after, first, session),
            tag.Success ? tag.Groups["tag"].Value : "bridge",
            match.Groups["frames"].Success ? Whole(match.Groups["frames"]) : null,
            first.Line);
    }

    // live.py:168: the last exception code this launch wrote itself before the stop.
    private static string? LastOwnCode(Row[] before) =>
        Of(before, BridgeLog.Exception).Where(row => Own(row.Line.Text)).Select(row => row.Line.Match.Groups["code"].Value).LastOrDefault();

    // live.py:211: the last "it faulted in" before the stop, else one within 600 characters after it.
    private static string? FaultModule(Row[] after, Row stop, string session)
    {
        Match match = stop.Line.Match;
        int end = stop.Offset + match.Index + match.Length;
        Row[] owners = Of(after, BridgeLog.FaultedIn);
        Row? owner = owners.LastOrDefault(row => row.Number < stop.Number)
            ?? owners.FirstOrDefault(row => row.Number >= stop.Number && row.Start >= end && row.Start + row.Line.Match.Length <= Math.Min(session.Length, end + 600));
        return owner is null ? null : DecisiveEvidence.FileName(owner.Line.Match.Groups["module"].Value);
    }

    // model.py:175: the code on one of the four lines after the block's marker.
    private static Row? CrashCode(Row[] after, Row marker) =>
        Of(after, BridgeLog.Exception).FirstOrDefault(row => row.Number > marker.Number && row.Number <= marker.Number + 4);

    private static BridgeStopKind KindOf(LineKind kind) =>
        kind == BridgeLog.Stopped ? BridgeStopKind.Stopped
        : kind == BridgeLog.EvaluateRaised ? BridgeStopKind.EvaluateRaised
        : kind == BridgeLog.SynthRaised ? BridgeStopKind.SynthRaised
        : kind == BridgeLog.FlowStopped ? BridgeStopKind.FlowStopped
        : BridgeStopKind.MirrorRefused;

    // live.py:196: the words every stop of a failed resource adds.
    private static string Cleaned(string why) => CleanedWords().Replace(why, string.Empty).Trim().TrimEnd('.');

    private static bool Own(string line) => !BridgeLog.Reprinted().IsMatch(line) && !line.Contains(BridgeLog.CarriedCrash, StringComparison.Ordinal);

    private static NamedCode Coded(LogLine line) => new(line.Match.Groups["code"].Value, line.Match.Groups["name"].Value, line);

    private static long Whole(Group group) => long.Parse(group.Value, CultureInfo.InvariantCulture);

    private static Row[] Of(Row[] rows, LineKind kind) => [.. rows.Where(row => row.Line.Kind == kind)];

    // Each line of the session read as the kinds, with its line number and where it starts in the session.
    private static Row[] Rows(string session)
    {
        List<Row> rows = [];
        int offset = 0;
        string[] texts = session.Split('\n');
        for (int number = 0; number < texts.Length; number++)
        {
            rows.AddRange(LogLines.Of(texts[number], BridgeLog.Kinds).Select(line => new Row(number, offset, line)));
            offset += texts[number].Length + 1;
        }

        return [.. rows];
    }

    [GeneratedRegex(@" -- the results are named above --|;? the lines above say why", RegexOptions.CultureInvariant)]
    private static partial Regex CleanedWords();

    [GeneratedRegex(@"\[(?<tag>bridge|synth|vkmirror)\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Tag();

    private sealed record Row(int Number, int Offset, LogLine Line)
    {
        /// <summary>Where the kind's match starts in the session.</summary>
        public int Start => Offset + Line.Match.Index;
    }
}
