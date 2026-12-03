using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What the neural-upstream add-on wrote into ReShade.log under <c>[NRPRE]</c> (routes.py, <c>_analyse_upstream</c>), each fact in
/// the order of the log.
/// </summary>
/// <param name="Lines">Every <c>[NRPRE]</c> line.</param>
/// <param name="Enabled">Each <c>settings loaded: enabled=0|1</c>.</param>
/// <param name="Hooks">Each <c>hook N on NVSDK_NGX_..._EvaluateFeature: OK</c>.</param>
/// <param name="Created">Each <c>CreateFeature id=18 -> res=0x..</c>, with its result code.</param>
/// <param name="Snippet">Each <c>2b: snippet route</c>.</param>
/// <param name="Heartbeats">Each <c>HB #N</c> line's <c>key=value</c> pairs (<c>finalvalid</c>, <c>erfail</c>, <c>net</c>...).</param>
/// <param name="Ticks">Each <c>DIAG tick=.. run=N skip=M</c>, as the run and skip counts.</param>
/// <param name="Evaluations">Each <c>eval feat=.. render_subrect=WxH ... Output=WxH</c>, as the two sizes.</param>
/// <param name="EndedOnReset">
/// The last <c>[NRPRE]</c> line resets the add-on for a new device or a rebuilt swap chain and ReShade never shut down in order
/// after it; null otherwise.
/// </param>
internal sealed partial record UpstreamEvidence(
    IReadOnlyList<LogLine> Lines,
    IReadOnlyList<Fact<bool>> Enabled,
    IReadOnlyList<LogLine> Hooks,
    IReadOnlyList<Fact<string>> Created,
    IReadOnlyList<LogLine> Snippet,
    IReadOnlyList<Fact<IReadOnlyDictionary<string, string>>> Heartbeats,
    IReadOnlyList<Fact<(long Run, long Skip)>> Ticks,
    IReadOnlyList<Fact<(PixelSize? Render, PixelSize? Output)>> Evaluations,
    LogLine? EndedOnReset)
{
    public static readonly LineKind Said = Kind("nrpre", SaidLine());
    public static readonly LineKind Settings = Kind("nrpre-settings", SettingsLine());
    public static readonly LineKind Hook = Kind("nrpre-hook", HookLine());
    public static readonly LineKind Create = Kind("nrpre-create", CreateLine());
    public static readonly LineKind SnippetRoute = Kind("nrpre-snippet", SnippetLine());
    public static readonly LineKind Heartbeat = Kind("nrpre-heartbeat", HeartbeatLine());
    public static readonly LineKind Tick = Kind("nrpre-tick", TickLine());
    public static readonly LineKind Evaluation = Kind("nrpre-evaluation", EvaluationLine());
    public static readonly LineKind Reset = Kind("nrpre-reset", ResetLine());

    public static IReadOnlyList<LineKind> Kinds { get; } = [Said, Settings, Hook, Create, SnippetRoute, Heartbeat, Tick, Evaluation, Reset];

    // Not ReshadeLog's own helper: its list holds these kinds, and calling into it here would start its initialisation first.
    private static LineKind Kind(string name, Regex pattern) => new($"{ReshadeLog.Reader}.{name}", ReshadeLog.Reader, pattern);

    /// <summary>The add-on's facts among <paramref name="lines"/>, the lines of ReShade's session in order.</summary>
    public static UpstreamEvidence Of(IReadOnlyList<LogLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return new UpstreamEvidence(
            Of(lines, Said),
            [.. Of(lines, Settings).Select(line => new Fact<bool>(line.Match.Groups["on"].Value != "0", line))],
            Of(lines, Hook),
            [.. Of(lines, Create).Select(line => new Fact<string>(line.Match.Groups["code"].Value, line))],
            Of(lines, SnippetRoute),
            [.. Of(lines, Heartbeat).Select(line => new Fact<IReadOnlyDictionary<string, string>>(Pairs(line.Text), line))],
            [.. Of(lines, Tick).Select(line => new Fact<(long, long)>((Whole(line, "run"), Whole(line, "skip")), line))],
            [.. Of(lines, Evaluation).Select(line => new Fact<(PixelSize?, PixelSize?)>((PixelSize.Parse(line.Match.Groups["render"].Value), PixelSize.Parse(line.Match.Groups["output"].Value)), line))],
            EndOnReset(lines));
    }

    internal static IReadOnlyList<LogLine> Of(IReadOnlyList<LogLine> lines, LineKind kind) => [.. lines.Where(line => line.Kind == kind)];

    // routes.py:1098: a reset that is the add-on's last word, with no orderly shutdown after it.
    private static LogLine? EndOnReset(IReadOnlyList<LogLine> lines)
    {
        int last = -1;
        for (int at = 0; at < lines.Count; at++)
        {
            if (lines[at].Kind == Said)
            {
                last = at;
            }
        }

        if (last < 0 || !ResetLine().IsMatch(lines[last].Text))
        {
            return null;
        }

        return lines.Skip(last).Any(line => line.Kind == ReshadeLog.Shutdown) ? null : lines[last];
    }

    private static long Whole(LogLine line, string group) => long.Parse(line.Match.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);

    // A key written twice keeps its last value.
    private static Dictionary<string, string> Pairs(string text) =>
        PairWord().Matches(text).Reverse().DistinctBy(pair => pair.Groups["key"].Value, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Groups["key"].Value, pair => pair.Groups["value"].Value, StringComparer.Ordinal);

    // routes.py:1098.
    [GeneratedRegex(@"\[NRPRE\] (?<body>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SaidLine();

    // routes.py:1070.
    [GeneratedRegex(@"\[NRPRE\] settings loaded: enabled=(?<on>\d)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SettingsLine();

    // routes.py:1072.
    [GeneratedRegex(@"\[NRPRE\] hook \d+ on NVSDK_NGX_\w+_EvaluateFeature: OK", RegexOptions.CultureInvariant)]
    private static partial Regex HookLine();

    // routes.py:1074.
    [GeneratedRegex(@"\[NRPRE\] CreateFeature id=18 -> res=(?<code>0x[0-9A-Fa-f]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateLine();

    // routes.py:1075.
    [GeneratedRegex(@"\[NRPRE\] 2b: snippet route", RegexOptions.CultureInvariant)]
    private static partial Regex SnippetLine();

    // routes.py:1077 to 1085.
    [GeneratedRegex(@"\[NRPRE\] HB #\d+ ", RegexOptions.CultureInvariant)]
    private static partial Regex HeartbeatLine();

    // routes.py:1084.
    [GeneratedRegex(@"\[NRPRE\] DIAG tick=\d+ run=(?<run>\d{1,18}) skip=(?<skip>\d{1,18})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex TickLine();

    // routes.py:1087.
    [GeneratedRegex(@"\[NRPRE\] eval feat=\d+\s+render_subrect=(?<render>\d+x\d+).*?Output=(?<output>\d+x\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluationLine();

    // routes.py:1100.
    [GeneratedRegex(@"\[NRPRE\] resetting state \((?:new device|swapchain recreated)\)", RegexOptions.CultureInvariant)]
    private static partial Regex ResetLine();

    [GeneratedRegex(@"\b(?<key>\w+)=(?<value>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex PairWord();
}
