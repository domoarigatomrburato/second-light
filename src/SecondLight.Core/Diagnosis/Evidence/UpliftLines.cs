using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>The lines GITC-Uplift writes into ReShade.log (routes.py, <c>_analyse_uplift</c>), declared as ReShade's kinds.</summary>
internal static partial class UpliftLines
{
    /// <summary>chain.py:1781: every line that names Uplift: the add-on spoke in this session, and the route's reader runs.</summary>
    public static readonly LineKind Named = LineKind.Of(ReshadeLog.Reader, "uplift", NamedLine());

    /// <summary>routes.py:947: <c>Uplift &lt;version&gt;[ (32-bit)] registered</c>, as the version and whether it is the 32-bit build.</summary>
    public static readonly LineKind<(string Version, bool ThirtyTwoBit)> Registration =
        LineKind.Of(ReshadeLog.Reader, "uplift-registered", RegisteredLine(), line => (line.Group("version") ?? string.Empty, line.Group("bits") is not null));

    /// <summary>routes.py:954: <c>... &lt;name&gt; is loaded and runs NR too</c>, as the name.</summary>
    public static readonly LineKind<string> OtherNrLoaded = LineKind.Of(ReshadeLog.Reader, "uplift-other-nr", OtherNrLine(), line => Trimmed(line, "who"));

    /// <summary>routes.py:969: <c>NVIDIA's DLSS loaded nvngx_dlssnr.dll from the game's folder</c>.</summary>
    public static readonly LineKind GameNgxLoaded = LineKind.Of(ReshadeLog.Reader, "uplift-game-ngx", GameNgxLine());

    /// <summary>routes.py:983: <c>nvngx_dlssnr.dll not found next to ...</c>.</summary>
    public static readonly LineKind NoRuntime = LineKind.Of(ReshadeLog.Reader, "uplift-runtime-missing", RuntimeMissingLine());

    /// <summary>routes.py:993: <c>Uplift's 64-bit helper could not start|stopped|did not answer ...</c>.</summary>
    public static readonly LineKind Helper = LineKind.Of(ReshadeLog.Reader, "uplift-helper-failed", HelperLine());

    /// <summary>routes.py:995: <c>Uplift could not start on this ...</c>.</summary>
    public static readonly LineKind NotStarted = LineKind.Of(ReshadeLog.Reader, "uplift-could-not-start", NotStartedLine());

    /// <summary>routes.py:996: <c>NR ran on the game's frame (...)</c>, as what is in the brackets.</summary>
    public static readonly LineKind<string> NrRan = LineKind.Of(ReshadeLog.Reader, "uplift-ran", RanLine(), line => Trimmed(line, "how"));

    /// <summary>routes.py:1020: <c>Enabled set to &lt;value&gt; in ReShade.ini</c>, as the value.</summary>
    public static readonly LineKind<string> Enabled = LineKind.Of(ReshadeLog.Reader, "uplift-switch", SwitchLine(), line => Trimmed(line, "value"));

    /// <summary>Every kind of the add-on.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } = [Named, Registration, OtherNrLoaded, GameNgxLoaded, NoRuntime, Helper, NotStarted, NrRan, Enabled];

    private static string Trimmed(LogLine line, string group) => (line.Group(group) ?? string.Empty).Trim();

    [GeneratedRegex(@"Uplift", RegexOptions.CultureInvariant)]
    private static partial Regex NamedLine();

    [GeneratedRegex(@"Uplift (?<version>\S+)(?<bits> \(32-bit\))? registered", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RegisteredLine();

    [GeneratedRegex(@"\[Uplift\] (?:warning: |error: |trace: )?(?<who>.+?) is loaded and runs NR too", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex OtherNrLine();

    [GeneratedRegex(@"NVIDIA's DLSS loaded nvngx_dlssnr\.dll from the game's folder", RegexOptions.CultureInvariant)]
    private static partial Regex GameNgxLine();

    [GeneratedRegex(@"nvngx_dlssnr\.dll not found next to", RegexOptions.CultureInvariant)]
    private static partial Regex RuntimeMissingLine();

    [GeneratedRegex(@"Uplift's 64-bit helper (?:could not start|stopped|did not answer)", RegexOptions.CultureInvariant)]
    private static partial Regex HelperLine();

    [GeneratedRegex(@"Uplift could not start on this ", RegexOptions.CultureInvariant)]
    private static partial Regex NotStartedLine();

    [GeneratedRegex(@"NR ran on the game's frame \((?<how>[^)]*)\)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex RanLine();

    [GeneratedRegex(@"Enabled set to (?<value>\w+) in ReShade\.ini", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SwitchLine();
}
