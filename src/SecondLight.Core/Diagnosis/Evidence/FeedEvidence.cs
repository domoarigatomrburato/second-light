using System.Globalization;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>The DLSS 5 add-on the feeder drives: <c>DLSS 5 add-on: &lt;file&gt; v&lt;version&gt; -- &lt;engine&gt;</c>.</summary>
/// <param name="File">The add-on's file as the line names it.</param>
/// <param name="Version">Its version (<c>v4.1.5</c>), or null when the line gives none.</param>
/// <param name="Engine">The engine's tag after <c>--</c> (<c>classic</c>), or null.</param>
/// <param name="Line">The line.</param>
internal sealed record FeedAddOn(string File, string? Version, string? Engine, LogLine Line);

/// <summary>The motion-vector provider: <c>DLSS5_MV_PROVIDER=n (name) -> technique (state)</c>.</summary>
/// <param name="Number">The provider's number.</param>
/// <param name="Name">Its name.</param>
/// <param name="Technique">The technique it maps to, or null for the feeder's own estimator.</param>
/// <param name="State">The technique's state (<c>enabled</c>, <c>not installed</c>...), or null for the feeder's own estimator.</param>
/// <param name="Line">The line.</param>
internal sealed record MvProvider(int Number, string Name, string? Technique, string? State, LogLine Line);

/// <summary>
/// What the feed log's last session says (diagnosis.md, "Every log and file the tool reads", the feed log's row), each list in the
/// order of the log.
/// </summary>
/// <param name="Blank">The session holds nothing but white space.</param>
/// <param name="Lines">Every line of the session read as the reader's kinds, in order.</param>
/// <param name="Attached">Each line saying the add-on attached, as its name (<c>dlss5-feed32</c>) and version.</param>
/// <param name="AddOns">The DLSS 5 add-on it drives.</param>
/// <param name="Techniques">Each <c>DLSS5_Feed.fx technique found|MISSING</c>, as whether it was found: the last counts.</param>
/// <param name="TechniqueFound">Each <c>technique found</c>, the 32-bit spelling included.</param>
/// <param name="NotLoaded">Each <c>... is not loaded</c>.</param>
/// <param name="Unresolved">Each <c>DLSS5_Feed.fx has not resolved yet</c>: ReShade may still be compiling.</param>
/// <param name="StillCompiling">
/// The last <c>has not resolved yet</c> after the last <c>technique MISSING</c>, with no <c>is not loaded</c>, <c>technique found</c>
/// or frame after that MISSING; null otherwise.
/// </param>
/// <param name="Providers">The motion-vector providers named: the last counts.</param>
/// <param name="MvProbes">Each <c>MV probe ... N% non-zero</c>, as the percentage.</param>
/// <param name="DepthProbes">Each <c>Depth probe</c>, as whether it says the sampled depth is flat.</param>
/// <param name="HostSpawned">Each <c>[feed32] host spawned</c>: the 64-bit helper started.</param>
/// <param name="HostConnected">Each <c>host connected</c>.</param>
/// <param name="ProtocolMismatch">Each <c>speaks protocol vN, this add-on|host vM</c>, as the two versions.</param>
/// <param name="LateRegistration">Each <c>rejected late add-on registration</c>.</param>
/// <param name="HostLost">Each <c>host lost: pipe never appeared</c>: the feed stopped waiting for the helper.</param>
/// <param name="PresentProbeZero">Each <c>present probe: 0 presents / N frames fed</c>.</param>
/// <param name="KeptPresenting">Each <c>the game kept presenting</c>.</param>
/// <param name="Builds">Every size the feature was built at (<c>building: WxH</c>).</param>
/// <param name="GotRuntime">Lines only a runtime that reached the add-on writes.</param>
/// <param name="StopAfterLastFrame">The last <c>stopped: &lt;reason&gt;</c> after the last frame delivered (any, with none), as the reason; null with none.</param>
/// <param name="Decisive">The decisive lines.</param>
internal sealed record FeedEvidence(
    bool Blank,
    IReadOnlyList<LogLine> Lines,
    IReadOnlyList<Fact<(string Name, string Version)>> Attached,
    IReadOnlyList<FeedAddOn> AddOns,
    IReadOnlyList<Fact<bool>> Techniques,
    IReadOnlyList<LogLine> TechniqueFound,
    IReadOnlyList<LogLine> NotLoaded,
    IReadOnlyList<LogLine> Unresolved,
    LogLine? StillCompiling,
    IReadOnlyList<MvProvider> Providers,
    IReadOnlyList<Fact<int>> MvProbes,
    IReadOnlyList<Fact<bool>> DepthProbes,
    IReadOnlyList<LogLine> HostSpawned,
    IReadOnlyList<LogLine> HostConnected,
    IReadOnlyList<Fact<(int Theirs, int Ours)>> ProtocolMismatch,
    IReadOnlyList<LogLine> LateRegistration,
    IReadOnlyList<LogLine> HostLost,
    IReadOnlyList<LogLine> PresentProbeZero,
    IReadOnlyList<LogLine> KeptPresenting,
    IReadOnlyList<Fact<PixelSize>> Builds,
    IReadOnlyList<LogLine> GotRuntime,
    Fact<string>? StopAfterLastFrame,
    DecisiveEvidence Decisive)
{
    /// <summary>The evidence in <paramref name="text"/>, the log's tail: its last session read as <see cref="FeedLog.Kinds"/>.</summary>
    public static FeedEvidence Of(string text)
    {
        string session = FeedLog.Session(text);
        LogLine[] lines = [.. LogLines.Of(session, FeedLog.Kinds)];
        return new FeedEvidence(
            string.IsNullOrWhiteSpace(session),
            lines,
            [.. Of(lines, FeedLog.Attached).Select(line => new Fact<(string, string)>((line.Match.Groups["name"].Value, line.Match.Groups["version"].Value), line))],
            [.. Of(lines, FeedLog.AddOn).Select(AddOn)],
            [.. Of(lines, FeedLog.Technique).Select(line => new Fact<bool>(line.Match.Groups["state"].Value == "found", line))],
            Of(lines, FeedLog.TechniqueFound),
            Of(lines, FeedLog.NotLoaded),
            Of(lines, FeedLog.Unresolved),
            Pending(lines),
            [.. Of(lines, FeedLog.MvProvider).Select(Provider)],
            [.. Of(lines, FeedLog.MvProbe).Select(line => new Fact<int>(Whole(line, "percent"), line))],
            [.. Of(lines, FeedLog.DepthProbe).Select(line => new Fact<bool>(line.Text.Contains("sampled depth is flat", StringComparison.Ordinal), line))],
            Of(lines, FeedLog.HostSpawned),
            Of(lines, FeedLog.HostConnected),
            [.. Of(lines, FeedLog.ProtocolMismatch).Select(line => new Fact<(int, int)>((Whole(line, "theirs"), Whole(line, "ours")), line))],
            Of(lines, FeedLog.LateRegistration),
            Of(lines, FeedLog.HostLost),
            Of(lines, FeedLog.PresentProbeZero),
            Of(lines, FeedLog.KeptPresenting),
            [.. Of(lines, FeedLog.Building).Select(line => (Size: PixelSize.Parse(line.Match.Groups["size"].Value), Line: line)).Where(built => built.Size is not null).Select(built => new Fact<PixelSize>(built.Size!.Value, built.Line))],
            Of(lines, FeedLog.GotRuntime),
            LastStop(lines),
            DecisiveEvidence.Of(lines));
    }

    internal static LogLine[] Of(IEnumerable<LogLine> lines, LineKind kind) => [.. lines.Where(line => line.Kind == kind)];

    // The line's index in the session's lines; -1 with none. A line is read once per kind it matches, so the same line can sit at
    // two indices: the order of lines is what counts.
    private static int LastIndex(LogLine[] lines, Func<LogLine, bool> which) => Array.FindLastIndex(lines, line => which(line));

    // chain.py:1505 to 1520.
    private static LogLine? Pending(LogLine[] lines)
    {
        int missing = LastIndex(lines, line => line.Kind == FeedLog.Technique && line.Match.Groups["state"].Value == "MISSING");
        if (missing < 0)
        {
            return null;
        }

        LogLine[] after = lines[(missing + 1)..];
        bool settled = after.Any(line => line.Kind == FeedLog.NotLoaded || line.Kind == FeedLog.TechniqueFound || DecisiveLines.Local(line.Kind) == DecisiveLines.FrameDelivered);
        return settled ? null : after.LastOrDefault(line => line.Kind == FeedLog.Unresolved);
    }

    // chain.py:2245 to 2257.
    private static Fact<string>? LastStop(LogLine[] lines)
    {
        int frame = LastIndex(lines, line => DecisiveLines.Local(line.Kind) == DecisiveLines.FrameDelivered);
        LogLine? stop = lines[(frame + 1)..].LastOrDefault(line => DecisiveLines.Local(line.Kind) == DecisiveLines.Stopped);
        return stop is null ? null : new Fact<string>(stop.Match.Groups["reason"].Value.Trim().TrimEnd('.'), stop);
    }

    private static FeedAddOn AddOn(LogLine line)
    {
        System.Text.RegularExpressions.Match match = line.Match;
        return new FeedAddOn(match.Groups["file"].Value, Optional(match.Groups["version"]), Optional(match.Groups["engine"]), line);
    }

    private static MvProvider Provider(LogLine line)
    {
        System.Text.RegularExpressions.Match match = line.Match;
        return new MvProvider(Whole(line, "number"), match.Groups["name"].Value, Optional(match.Groups["technique"]), Optional(match.Groups["state"]), line);
    }

    private static string? Optional(System.Text.RegularExpressions.Group group) => group.Success ? group.Value : null;

    private static int Whole(LogLine line, string group) => int.Parse(line.Match.Groups[group].Value, CultureInfo.InvariantCulture);
}
