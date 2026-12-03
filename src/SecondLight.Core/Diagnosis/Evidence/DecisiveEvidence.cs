using System.Globalization;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A frame-rate line of the feed: <c>N frames: feed CPU X ms/frame ... (Y fps)</c>.</summary>
/// <param name="Frames">The frames the line counts.</param>
/// <param name="CpuMilliseconds">The feed's CPU time per frame, null when it is not a number.</param>
/// <param name="Fps">The frame rate, null when it is not a number.</param>
/// <param name="ToHelper">The line counts a pipe write: the frames went to the 64-bit helper.</param>
/// <param name="Line">The line.</param>
internal sealed record FeedRate(long Frames, double? CpuMilliseconds, double? Fps, bool ToHelper, LogLine Line);

/// <summary>A fault's stack by module, innermost first.</summary>
/// <param name="Crash">A crash's stack (<c>crash stack</c>), else an evaluate fault's (<c>evaluate fault stack</c>).</param>
/// <param name="Modules">The modules' file names, innermost first.</param>
/// <param name="Line">The line.</param>
internal sealed record FaultStack(bool Crash, IReadOnlyList<string> Modules, LogLine Line);

/// <summary>A crash or exception the add-on's handler recorded: <c>### CRASH RECORDED ###  exception 0x.. at .. in &lt;module&gt;; this add-on was last doing: &lt;step&gt;</c>.</summary>
/// <param name="Code">The exception code.</param>
/// <param name="Module">The file name of the module the address lies in, or null when the line names none.</param>
/// <param name="LastDoing">What the add-on was last doing, or null when the line does not say.</param>
/// <param name="Line">The line.</param>
internal sealed record CrashRecord(string Code, string? Module, string? LastDoing, LogLine Line);

/// <summary>A result code with its name: <c>0xBAD00005 (NVSDK_NGX_Result_FAIL_...)</c>.</summary>
/// <param name="Code">The code as written.</param>
/// <param name="Name">The name beside it, empty when it has none.</param>
/// <param name="Line">The line.</param>
internal sealed record NamedCode(string Code, string Name, LogLine Line);

/// <summary>
/// What one log says through the <see cref="DecisiveLines"/>, each fact in the order of the log; the diagnosis joins the three
/// logs' in the order its step 9 gives.
/// </summary>
internal sealed record DecisiveEvidence(
    IReadOnlyList<Fact<long>> Frames,
    IReadOnlyList<LogLine> FirstFrameFed,
    IReadOnlyList<FeedRate> Rates,
    IReadOnlyList<Fact<PixelSize?>> FeatureReady,
    IReadOnlyList<FaultStack> Stacks,
    IReadOnlyList<CrashRecord> Crashes,
    IReadOnlyList<Fact<string>> Dumps,
    IReadOnlyList<Fact<string>> EvaluateRaised,
    IReadOnlyList<Fact<string>> CreateFeatureRaised,
    IReadOnlyList<NamedCode> InitResults,
    IReadOnlyList<LogLine> NotInProcess,
    IReadOnlyList<LogLine> StandsDown,
    IReadOnlyList<Fact<string>> Stops,
    IReadOnlyList<LogLine> OldCompiler,
    IReadOnlyList<Fact<string>> Pacers,
    IReadOnlyList<Fact<bool>> NgxAvailable,
    IReadOnlyList<LogLine> NgxInitialised,
    IReadOnlyList<LogLine> ResourceBuildFailed,
    IReadOnlyList<LogLine> InvalidRedist)
{
    /// <summary>The highest frame number delivered or evaluated, 0 with none.</summary>
    public long MostFrames => Frames.Count == 0 ? 0 : Frames.Max(frame => frame.Value);

    /// <summary>The decisive facts among <paramref name="lines"/>, the lines of one log read as its reader's kinds.</summary>
    public static DecisiveEvidence Of(IReadOnlyList<LogLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return new DecisiveEvidence(
            Facts(lines, DecisiveLines.FrameDelivered, line => long.Parse(line.Match.Groups["frame"].Value, CultureInfo.InvariantCulture)),
            Kind(lines, DecisiveLines.FirstFrameFed),
            [.. Kind(lines, DecisiveLines.FeedRate).Select(Rate)],
            Facts(lines, DecisiveLines.FeatureReady, line => PixelSize.Parse(line.Match.Groups["size"].Value)),
            [.. Kind(lines, DecisiveLines.FaultStack).Select(Stack)],
            [.. Kind(lines, DecisiveLines.CrashRecorded).Select(Crash)],
            Facts(lines, DecisiveLines.CrashDump, line => line.Match.Groups["path"].Value),
            Facts(lines, DecisiveLines.EvaluateRaised, line => line.Match.Groups["code"].Value),
            Facts(lines, DecisiveLines.CreateFeatureRaised, line => line.Match.Groups["code"].Value),
            [.. Kind(lines, DecisiveLines.InitResult).Select(line => new NamedCode(line.Match.Groups["code"].Value, line.Match.Groups["name"].Value, line))],
            Kind(lines, DecisiveLines.NotInProcess),
            Kind(lines, DecisiveLines.StandsDown),
            Facts(lines, DecisiveLines.Stopped, line => line.Match.Groups["reason"].Value.Trim().TrimEnd('.')),
            Kind(lines, DecisiveLines.OldCompiler),
            Facts(lines, DecisiveLines.FramePacer, line => line.Match.Groups["what"].Value.Trim()),
            Facts(lines, DecisiveLines.NgxAvailable, line => line.Match.Groups["on"].Value == "1"),
            Kind(lines, DecisiveLines.NgxInitialised),
            Kind(lines, DecisiveLines.ResourceBuildFailed),
            Kind(lines, DecisiveLines.InvalidRedist));
    }

    /// <summary>The lines of <paramref name="lines"/> read as the kind named <paramref name="local"/>, whichever reader declared it.</summary>
    internal static IReadOnlyList<LogLine> Kind(IEnumerable<LogLine> lines, string local) => [.. lines.Where(line => DecisiveLines.Local(line.Kind) == local)];

    /// <summary>A fact read off each line of the kind named <paramref name="local"/>.</summary>
    internal static IReadOnlyList<Fact<T>> Facts<T>(IEnumerable<LogLine> lines, string local, Func<LogLine, T> value) =>
        [.. Kind(lines, local).Select(line => new Fact<T>(value(line), line))];

    /// <summary>The file name at the end of a Windows path, split on either slash on every host.</summary>
    internal static string FileName(string path) => PathParts.Split(path.Trim())[^1];

    private static FeedRate Rate(LogLine line)
    {
        System.Text.RegularExpressions.Match match = line.Match;
        return new FeedRate(
            long.Parse(match.Groups["frames"].Value, CultureInfo.InvariantCulture),
            LogNumbers.Decimal(match.Groups["cpu"].Value),
            LogNumbers.Decimal(match.Groups["fps"].Value),
            line.Text.Contains("pipe write", StringComparison.Ordinal),
            line);
    }

    private static FaultStack Stack(LogLine line)
    {
        System.Text.RegularExpressions.Match match = line.Match;
        string[] modules = match.Groups["chain"].Value.Split("<-", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new FaultStack(match.Groups["kind"].Value == "crash", [.. modules.Select(FileName)], line);
    }

    private static CrashRecord Crash(LogLine line)
    {
        System.Text.RegularExpressions.Match match = line.Match;
        System.Text.RegularExpressions.Group module = match.Groups["module"];
        System.Text.RegularExpressions.Group doing = match.Groups["doing"];
        return new CrashRecord(
            match.Groups["code"].Value,
            module.Success ? FileName(module.Value) : null,
            doing.Success ? doing.Value.Trim() : null,
            line);
    }
}
