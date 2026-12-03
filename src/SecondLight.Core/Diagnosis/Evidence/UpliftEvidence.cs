using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What GITC-Uplift wrote into ReShade.log (routes.py, <c>_analyse_uplift</c>), each fact in the order of the log.
/// </summary>
/// <param name="Said">Every line that names Uplift: the add-on spoke in this session.</param>
/// <param name="Registered">Each <c>Uplift &lt;version&gt;[ (32-bit)] registered</c>, as the version and whether it is the 32-bit build.</param>
/// <param name="OtherNr">Each <c>... &lt;name&gt; is loaded and runs NR too</c>, as the name.</param>
/// <param name="GameNgx">Each <c>NVIDIA's DLSS loaded nvngx_dlssnr.dll from the game's folder</c>.</param>
/// <param name="RuntimeMissing">Each <c>nvngx_dlssnr.dll not found next to ...</c>.</param>
/// <param name="HelperFailed">Each <c>Uplift's 64-bit helper could not start|stopped|did not answer ...</c>.</param>
/// <param name="CouldNotStart">Each <c>Uplift could not start on this ...</c>.</param>
/// <param name="Ran">Each <c>NR ran on the game's frame (...)</c>, as what is in the brackets.</param>
/// <param name="Switch">Each <c>Enabled set to &lt;value&gt; in ReShade.ini</c>, as the value.</param>
internal sealed partial record UpliftEvidence(
    IReadOnlyList<LogLine> Said,
    IReadOnlyList<Fact<(string Version, bool ThirtyTwoBit)>> Registered,
    IReadOnlyList<Fact<string>> OtherNr,
    IReadOnlyList<LogLine> GameNgx,
    IReadOnlyList<LogLine> RuntimeMissing,
    IReadOnlyList<LogLine> HelperFailed,
    IReadOnlyList<LogLine> CouldNotStart,
    IReadOnlyList<Fact<string>> Ran,
    IReadOnlyList<Fact<string>> Switch)
{
    public static readonly LineKind Named = Kind("uplift", NamedLine());
    public static readonly LineKind Registration = Kind("uplift-registered", RegisteredLine());
    public static readonly LineKind OtherNrLoaded = Kind("uplift-other-nr", OtherNrLine());
    public static readonly LineKind GameNgxLoaded = Kind("uplift-game-ngx", GameNgxLine());
    public static readonly LineKind NoRuntime = Kind("uplift-runtime-missing", RuntimeMissingLine());
    public static readonly LineKind Helper = Kind("uplift-helper-failed", HelperLine());
    public static readonly LineKind NotStarted = Kind("uplift-could-not-start", NotStartedLine());
    public static readonly LineKind NrRan = Kind("uplift-ran", RanLine());
    public static readonly LineKind Enabled = Kind("uplift-switch", SwitchLine());

    public static IReadOnlyList<LineKind> Kinds { get; } = [Named, Registration, OtherNrLoaded, GameNgxLoaded, NoRuntime, Helper, NotStarted, NrRan, Enabled];

    // Not ReshadeLog's own helper: its list holds these kinds, and calling into it here would start its initialisation first.
    private static LineKind Kind(string name, Regex pattern) => new($"{ReshadeLog.Reader}.{name}", ReshadeLog.Reader, pattern);

    /// <summary>The add-on's facts among <paramref name="lines"/>, the lines of ReShade's session in order.</summary>
    public static UpliftEvidence Of(IReadOnlyList<LogLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return new UpliftEvidence(
            UpstreamEvidence.Of(lines, Named),
            [.. UpstreamEvidence.Of(lines, Registration).Select(line => new Fact<(string, bool)>((line.Match.Groups["version"].Value, line.Match.Groups["bits"].Success), line))],
            Group(lines, OtherNrLoaded, "who"),
            UpstreamEvidence.Of(lines, GameNgxLoaded),
            UpstreamEvidence.Of(lines, NoRuntime),
            UpstreamEvidence.Of(lines, Helper),
            UpstreamEvidence.Of(lines, NotStarted),
            Group(lines, NrRan, "how"),
            Group(lines, Enabled, "value"));
    }

    private static Fact<string>[] Group(IReadOnlyList<LogLine> lines, LineKind kind, string group) =>
        [.. UpstreamEvidence.Of(lines, kind).Select(line => new Fact<string>(line.Match.Groups[group].Value.Trim(), line))];

    // chain.py:1781: the route's reader runs when the session names Uplift at all.
    [GeneratedRegex(@"Uplift", RegexOptions.CultureInvariant)]
    private static partial Regex NamedLine();

    // routes.py:947.
    [GeneratedRegex(@"Uplift (?<version>\S+)(?<bits> \(32-bit\))? registered", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RegisteredLine();

    // routes.py:954.
    [GeneratedRegex(@"\[Uplift\] (?:warning: |error: |trace: )?(?<who>.+?) is loaded and runs NR too", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex OtherNrLine();

    // routes.py:969.
    [GeneratedRegex(@"NVIDIA's DLSS loaded nvngx_dlssnr\.dll from the game's folder", RegexOptions.CultureInvariant)]
    private static partial Regex GameNgxLine();

    // routes.py:983.
    [GeneratedRegex(@"nvngx_dlssnr\.dll not found next to", RegexOptions.CultureInvariant)]
    private static partial Regex RuntimeMissingLine();

    // routes.py:993.
    [GeneratedRegex(@"Uplift's 64-bit helper (?:could not start|stopped|did not answer)", RegexOptions.CultureInvariant)]
    private static partial Regex HelperLine();

    // routes.py:995.
    [GeneratedRegex(@"Uplift could not start on this ", RegexOptions.CultureInvariant)]
    private static partial Regex NotStartedLine();

    // routes.py:996.
    [GeneratedRegex(@"NR ran on the game's frame \((?<how>[^)]*)\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RanLine();

    // routes.py:1020.
    [GeneratedRegex(@"Enabled set to (?<value>\w+) in ReShade\.ini", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SwitchLine();
}
