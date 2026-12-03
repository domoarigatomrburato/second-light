using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The lines the neural-upstream add-on writes into ReShade.log under <c>[NRPRE]</c> (routes.py, <c>_analyse_upstream</c>), declared
/// as ReShade's kinds; <see cref="ReshadeEvidence.EndedOnReset"/> spans them.
/// </summary>
internal static partial class UpstreamLines
{
    // Every line of these kinds holds the tag: a line without it is not tried against their patterns.
    private static readonly LineGate _tagged = new("[NRPRE]");

    /// <summary>routes.py:1098: every <c>[NRPRE]</c> line.</summary>
    public static readonly LineKind Said = LineKind.Of(ReshadeLog.Reader, "nrpre", SaidLine(), gate: _tagged);

    /// <summary>routes.py:1070: <c>settings loaded: enabled=0|1</c>, as whether it is on.</summary>
    public static readonly LineKind<bool> Settings = LineKind.Of(ReshadeLog.Reader, "nrpre-settings", SettingsLine(), line => line.Group("on") != "0", gate: _tagged);

    /// <summary>routes.py:1072: <c>hook N on NVSDK_NGX_..._EvaluateFeature: OK</c>.</summary>
    public static readonly LineKind Hook = LineKind.Of(ReshadeLog.Reader, "nrpre-hook", HookLine(), gate: _tagged);

    /// <summary>routes.py:1074: <c>CreateFeature id=18 -> res=0x..</c>, as the result code.</summary>
    public static readonly LineKind<string> Create = LineKind.Of(ReshadeLog.Reader, "nrpre-create", CreateLine(), line => line.Group("code") ?? string.Empty, gate: _tagged);

    /// <summary>routes.py:1075: <c>2b: snippet route</c>.</summary>
    public static readonly LineKind SnippetRoute = LineKind.Of(ReshadeLog.Reader, "nrpre-snippet", SnippetLine(), gate: _tagged);

    /// <summary>routes.py:1077 to 1085: <c>HB #N</c>, as its <c>key=value</c> pairs (<c>finalvalid</c>, <c>erfail</c>, <c>net</c>...).</summary>
    public static readonly LineKind<IReadOnlyDictionary<string, string>> Heartbeat = LineKind.Of(ReshadeLog.Reader, "nrpre-heartbeat", HeartbeatLine(), Pairs, gate: _tagged);

    /// <summary>routes.py:1084: <c>DIAG tick=.. run=N skip=M</c>, as the run and skip counts.</summary>
    public static readonly LineKind<(long Run, long Skip)> Tick =
        LineKind.Of(ReshadeLog.Reader, "nrpre-tick", TickLine(), line => (LogNumbers.Whole(line.Group("run")) ?? 0, LogNumbers.Whole(line.Group("skip")) ?? 0), gate: _tagged);

    /// <summary>routes.py:1087: <c>eval feat=.. render_subrect=WxH ... Output=WxH</c>, as the two sizes.</summary>
    public static readonly LineKind<(PixelSize? Render, PixelSize? Output)> Evaluation =
        LineKind.Of(ReshadeLog.Reader, "nrpre-evaluation", EvaluationLine(), line => (PixelSize.Parse(line.Group("render")), PixelSize.Parse(line.Group("output"))), gate: _tagged);

    /// <summary>routes.py:1100: <c>resetting state (new device|swapchain recreated)</c>.</summary>
    public static readonly LineKind Reset = LineKind.Of(ReshadeLog.Reader, "nrpre-reset", ResetLine(), gate: _tagged);

    /// <summary>Every kind of the add-on.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } = [Said, Settings, Hook, Create, SnippetRoute, Heartbeat, Tick, Evaluation, Reset];

    // A key written twice keeps its last value.
    private static IReadOnlyDictionary<string, string> Pairs(LogLine line) =>
        PairWord().Matches(line.Text).Reverse().DistinctBy(pair => pair.Groups["key"].Value, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Groups["key"].Value, pair => pair.Groups["value"].Value, StringComparer.Ordinal);

    [GeneratedRegex(@"\[NRPRE\] (?<body>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SaidLine();

    [GeneratedRegex(@"\[NRPRE\] settings loaded: enabled=(?<on>\d)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SettingsLine();

    [GeneratedRegex(@"\[NRPRE\] hook \d+ on NVSDK_NGX_\w+_EvaluateFeature: OK", RegexOptions.CultureInvariant)]
    private static partial Regex HookLine();

    [GeneratedRegex(@"\[NRPRE\] CreateFeature id=18 -> res=(?<code>0x[0-9A-Fa-f]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex CreateLine();

    [GeneratedRegex(@"\[NRPRE\] 2b: snippet route", RegexOptions.CultureInvariant)]
    private static partial Regex SnippetLine();

    [GeneratedRegex(@"\[NRPRE\] HB #\d+ ", RegexOptions.CultureInvariant)]
    private static partial Regex HeartbeatLine();

    [GeneratedRegex(@"\[NRPRE\] DIAG tick=\d+ run=(?<run>\d{1,18}) skip=(?<skip>\d{1,18})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex TickLine();

    [GeneratedRegex(@"\[NRPRE\] eval feat=\d+\s+render_subrect=(?<render>\d+x\d+).*?Output=(?<output>\d+x\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EvaluationLine();

    [GeneratedRegex(@"\[NRPRE\] resetting state \((?:new device|swapchain recreated)\)", RegexOptions.CultureInvariant)]
    private static partial Regex ResetLine();

    [GeneratedRegex(@"\b(?<key>\w+)=(?<value>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex PairWord();
}
