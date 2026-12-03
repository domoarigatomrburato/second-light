using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The feeder add-on's log, <c>dlss5-feed.log</c> beside the exe (diagnosis.md, "Every log and file the tool reads"): its tail,
/// cut to the last session, with the block NGX's own log copied into it removed, read as the kinds below.
/// </summary>
internal static partial class FeedLog
{
    public const string Reader = "feed";

    /// <summary>The log's file name, beside the exe.</summary>
    public const string FileName = "dlss5-feed.log";

    /// <summary>How much of the log's end is read.</summary>
    public const int Cap = 400_000;

    /// <summary>model.py:311: the session marker, <c>&lt;clock&gt; dlss5-feed[32] &lt;version&gt; ... attached.</c> or <c>attached;</c> (<c>attached AGAIN</c> is not it), as the add-on's name (<c>dlss5-feed32</c>) and version.</summary>
    public static readonly LineKind<(string Name, string Version)> Attached = LineKind.Of(Reader, "attached", AttachedLine(), line => (Text(line, "name"), Text(line, "version")));

    /// <summary>chain.py:1484 and 1115: the DLSS 5 add-on the feeder drives, its version and engine tag (<c>classic</c>).</summary>
    public static readonly LineKind<FeedAddOn> AddOn = LineKind.Of(Reader, "addon", AddOnLine(), line => new FeedAddOn(Text(line, "file"), line.Group("version"), line.Group("engine")));

    /// <summary>chain.py:1496: <c>DLSS5_Feed.fx technique found|MISSING</c>, as whether it was found: the last counts.</summary>
    public static readonly LineKind<bool> Technique = LineKind.Of(Reader, "technique", TechniqueLine(), line => line.Group("state") == "found");

    /// <summary>chain.py:1499: <c>technique found</c>, the 32-bit feed's spelling (<c>effects: technique found</c>) included.</summary>
    public static readonly LineKind TechniqueFound = LineKind.Of(Reader, "technique-found", TechniqueFoundLine());

    /// <summary>chain.py:1501: <c>... is not loaded</c>.</summary>
    public static readonly LineKind NotLoaded = LineKind.Of(Reader, "not-loaded", NotLoadedLine());

    /// <summary>chain.py:1519: <c>DLSS5_Feed.fx has not resolved yet</c>: ReShade may still be compiling the shader.</summary>
    public static readonly LineKind Unresolved = LineKind.Of(Reader, "unresolved", UnresolvedLine());

    /// <summary>chain.py:1050: the motion-vector provider named: the last counts.</summary>
    public static readonly LineKind<MvProvider> MvProvider = LineKind.Of(Reader, "mv-provider", MvProviderLine(), Provider);

    /// <summary>chain.py:1597: <c>MV probe ... N% non-zero</c>, as the percentage.</summary>
    public static readonly LineKind<int> MvProbe = LineKind.Of(Reader, "mv-probe", MvProbeLine(), line => Small(line, "percent"));

    /// <summary>chain.py:1612: <c>Depth probe</c>, as whether it says the sampled depth is flat: the last counts.</summary>
    public static readonly LineKind<bool> DepthProbe = LineKind.Of(Reader, "depth-probe", DepthProbeLine(), line => line.Text.Contains("sampled depth is flat", StringComparison.Ordinal));

    /// <summary>chain.py:1623 and helper.py:155: <c>[feed32] host spawned</c>: the 64-bit helper started; the helper's log is tied to the last.</summary>
    public static readonly LineKind HostSpawned = LineKind.Of(Reader, "host-spawned", HostSpawnedLine());

    /// <summary>chain.py:1625: <c>host connected</c>.</summary>
    public static readonly LineKind HostConnected = LineKind.Of(Reader, "host-connected", HostConnectedLine());

    /// <summary>chain.py:1628: <c>speaks protocol vN, this add-on|host vM</c>, as the two versions.</summary>
    public static readonly LineKind<(int Theirs, int Ours)> ProtocolMismatch = LineKind.Of(Reader, "protocol-mismatch", ProtocolMismatchLine(), line => (Small(line, "theirs"), Small(line, "ours")));

    /// <summary>chain.py:1654: <c>rejected late add-on registration</c>.</summary>
    public static readonly LineKind LateRegistration = LineKind.Of(Reader, "late-registration", LateRegistrationLine());

    /// <summary>helper.py:187: <c>host lost: pipe never appeared</c>: the feed stopped waiting for the helper.</summary>
    public static readonly LineKind HostLost = LineKind.Of(Reader, "host-lost", HostLostLine());

    /// <summary>helper.py:295: <c>present probe: 0 presents / N frames fed</c>.</summary>
    public static readonly LineKind PresentProbeZero = LineKind.Of(Reader, "present-probe-zero", PresentProbeZeroLine());

    /// <summary>helper.py:296: <c>the game kept presenting</c>.</summary>
    public static readonly LineKind KeptPresenting = LineKind.Of(Reader, "kept-presenting", KeptPresentingLine());

    /// <summary>chain.py:1681: every size the feature was built at (<c>building: WxH</c>); null for a size too large to be one.</summary>
    public static readonly LineKind<PixelSize?> Building = LineKind.Of(Reader, "building", BuildingLine(), line => PixelSize.Parse(line.Group("size")), LineKeep.All);

    /// <summary>Lines only a runtime that reached the add-on writes.</summary>
    public static readonly LineKind GotRuntime = DecisiveKinds.GotRuntime(Reader);

    /// <summary>The decisive lines, as the feed writes them.</summary>
    public static readonly DecisiveKinds Decisive = new(Reader);

    /// <summary>The kinds the reader declares, the decisive ones included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        Attached, AddOn, Technique, TechniqueFound, NotLoaded, Unresolved, MvProvider, MvProbe, DepthProbe, HostSpawned, HostConnected,
        ProtocolMismatch, LateRegistration, HostLost, PresentProbeZero, KeptPresenting, Building, GotRuntime, .. Decisive.All,
    ];

    /// <summary>The log beside the exe in <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<FeedEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.Read(Path.Join(gameFolder, FileName), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<FeedEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, FeedEvidence.Of);

    /// <summary>The last session of <paramref name="text"/> without NGX's copied block: from the last line that says the add-on attached.</summary>
    public static string Session(string text) => WithoutNgxBlock(LogSessions.Last(text, AttachedLine()));

    /// <summary>
    /// <paramref name="text"/> without the blocks the feeder copies from NGX's own log (evidence.py:138): from a line holding
    /// <c>===== NGX's own log</c> to the line holding <c>end of NGX's own log</c>, or up to the feeder's next own line (one holding
    /// <c>[feed</c>), or to the end. NGX's words (<c>-> 0x00000001</c>, <c>feature</c>, <c>frame</c>) would read as the feeder's.
    /// </summary>
    public static string WithoutNgxBlock(string text)
    {
        string[] lines = text.Split('\n');
        List<string> kept = [];
        for (int at = 0; at < lines.Length; at++)
        {
            if (!lines[at].Contains("===== NGX's own log", StringComparison.Ordinal))
            {
                kept.Add(lines[at]);
                continue;
            }

            while (at + 1 < lines.Length)
            {
                string next = lines[at + 1];
                if (next.Contains("end of NGX's own log", StringComparison.OrdinalIgnoreCase))
                {
                    at++;
                    break;
                }

                if (next.Contains("[feed", StringComparison.Ordinal))
                {
                    break;
                }

                at++;
            }
        }

        return string.Join('\n', kept);
    }

    private static string Text(LogLine line, string group) => line.Group(group) ?? string.Empty;

    // A count the pattern bounds to nine digits.
    private static int Small(LogLine line, string group) => (int)(LogNumbers.Whole(line.Group(group)) ?? 0);

    private static MvProvider Provider(LogLine line) => new(Small(line, "number"), Text(line, "name"), line.Group("technique"), line.Group("state"));

    [GeneratedRegex(@"^[\d:.]+\s+(?<name>dlss5-feed\S*)\s(?<version>\S+).*attached[.;]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AttachedLine();

    [GeneratedRegex(@"DLSS 5 add-on: (?<file>\S+)(?: (?<version>v[\d.]+)(?: \([^)]*\))? -- (?<engine>\S+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnLine();

    [GeneratedRegex(@"DLSS5_Feed\.fx technique (?<state>found|MISSING)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex TechniqueLine();

    [GeneratedRegex(@"technique found", RegexOptions.CultureInvariant)]
    private static partial Regex TechniqueFoundLine();

    [GeneratedRegex(@"is not loaded", RegexOptions.CultureInvariant)]
    private static partial Regex NotLoadedLine();

    [GeneratedRegex(@"DLSS5_Feed\.fx has not resolved yet", RegexOptions.CultureInvariant)]
    private static partial Regex UnresolvedLine();

    [GeneratedRegex(@"DLSS5_MV_PROVIDER=(?<number>\d{1,9}) \((?<name>[^)]+)\) -> (?:(?<own>DLSS5_Feed\.fx's own estimator)|(?<technique>\S+) \((?<state>[^)]+)\))", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MvProviderLine();

    [GeneratedRegex(@"MV probe.*?(?<percent>\d{1,3})% non-zero", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MvProbeLine();

    [GeneratedRegex(@"Depth probe", RegexOptions.CultureInvariant)]
    private static partial Regex DepthProbeLine();

    [GeneratedRegex(@"\[feed\d*\] host spawned", RegexOptions.CultureInvariant)]
    private static partial Regex HostSpawnedLine();

    [GeneratedRegex(@"host connected", RegexOptions.CultureInvariant)]
    private static partial Regex HostConnectedLine();

    [GeneratedRegex(@"speaks protocol v(?<theirs>\d{1,9}), this (?:add-on|host) v(?<ours>\d{1,9})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ProtocolMismatchLine();

    [GeneratedRegex(@"rejected late add-on registration", RegexOptions.CultureInvariant)]
    private static partial Regex LateRegistrationLine();

    [GeneratedRegex(@"\[feed\d*\] host lost: pipe never appeared", RegexOptions.CultureInvariant)]
    private static partial Regex HostLostLine();

    [GeneratedRegex(@"present probe: 0 presents / \d+ frames fed", RegexOptions.CultureInvariant)]
    private static partial Regex PresentProbeZeroLine();

    [GeneratedRegex(@"the game kept presenting", RegexOptions.CultureInvariant)]
    private static partial Regex KeptPresentingLine();

    [GeneratedRegex(@"building: (?<size>\d+x\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex BuildingLine();
}
