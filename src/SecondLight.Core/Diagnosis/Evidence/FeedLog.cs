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

    public static readonly LineKind Attached = Kind("attached", AttachedLine());
    public static readonly LineKind AddOn = Kind("addon", AddOnLine());
    public static readonly LineKind Technique = Kind("technique", TechniqueLine());
    public static readonly LineKind TechniqueFound = Kind("technique-found", TechniqueFoundLine());
    public static readonly LineKind NotLoaded = Kind("not-loaded", NotLoadedLine());
    public static readonly LineKind Unresolved = Kind("unresolved", UnresolvedLine());
    public static readonly LineKind MvProvider = Kind("mv-provider", MvProviderLine());
    public static readonly LineKind MvProbe = Kind("mv-probe", MvProbeLine());
    public static readonly LineKind DepthProbe = Kind("depth-probe", DepthProbeLine());
    public static readonly LineKind HostSpawned = Kind("host-spawned", HostSpawnedLine());
    public static readonly LineKind HostConnected = Kind("host-connected", HostConnectedLine());
    public static readonly LineKind ProtocolMismatch = Kind("protocol-mismatch", ProtocolMismatchLine());
    public static readonly LineKind LateRegistration = Kind("late-registration", LateRegistrationLine());
    public static readonly LineKind HostLost = Kind("host-lost", HostLostLine());
    public static readonly LineKind PresentProbeZero = Kind("present-probe-zero", PresentProbeZeroLine());
    public static readonly LineKind KeptPresenting = Kind("kept-presenting", KeptPresentingLine());
    public static readonly LineKind Building = Kind("building", BuildingLine());
    public static readonly LineKind GotRuntime = DecisiveLines.GotRuntimeFor(Reader);

    /// <summary>The kinds the reader declares, the decisive ones (<see cref="DecisiveLines"/>) included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        Attached, AddOn, Technique, TechniqueFound, NotLoaded, Unresolved, MvProvider, MvProbe, DepthProbe, HostSpawned, HostConnected,
        ProtocolMismatch, LateRegistration, HostLost, PresentProbeZero, KeptPresenting, Building, GotRuntime, .. DecisiveLines.For(Reader),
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

    private static LineKind Kind(string name, Regex pattern) => new($"{Reader}.{name}", Reader, pattern);

    // model.py:311: the session marker, "<clock> dlss5-feed[32] <version> ... attached." or "attached;" ("attached AGAIN" is not it).
    [GeneratedRegex(@"^[\d:.]+\s+(?<name>dlss5-feed\S*)\s(?<version>\S+).*attached[.;]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AttachedLine();

    // chain.py:1484 and 1115: the DLSS 5 add-on the feeder drives, its version and engine tag ("classic").
    [GeneratedRegex(@"DLSS 5 add-on: (?<file>\S+)(?: (?<version>v[\d.]+)(?: \([^)]*\))? -- (?<engine>\S+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnLine();

    // chain.py:1496: the last one counts.
    [GeneratedRegex(@"DLSS5_Feed\.fx technique (?<state>found|MISSING)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex TechniqueLine();

    // chain.py:1499: the 32-bit feed's spelling, "effects: technique found".
    [GeneratedRegex(@"technique found", RegexOptions.CultureInvariant)]
    private static partial Regex TechniqueFoundLine();

    // chain.py:1501.
    [GeneratedRegex(@"is not loaded", RegexOptions.CultureInvariant)]
    private static partial Regex NotLoadedLine();

    // chain.py:1519: ReShade may still be compiling the shader.
    [GeneratedRegex(@"DLSS5_Feed\.fx has not resolved yet", RegexOptions.CultureInvariant)]
    private static partial Regex UnresolvedLine();

    // chain.py:1050: "DLSS5_MV_PROVIDER=n (name) -> technique (state)", or the feeder's own estimator.
    [GeneratedRegex(@"DLSS5_MV_PROVIDER=(?<number>\d{1,9}) \((?<name>[^)]+)\) -> (?:(?<own>DLSS5_Feed\.fx's own estimator)|(?<technique>\S+) \((?<state>[^)]+)\))", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MvProviderLine();

    // chain.py:1597.
    [GeneratedRegex(@"MV probe.*?(?<percent>\d{1,3})% non-zero", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex MvProbeLine();

    // chain.py:1612: the last one says whether the sampled depth is flat.
    [GeneratedRegex(@"Depth probe", RegexOptions.CultureInvariant)]
    private static partial Regex DepthProbeLine();

    // chain.py:1623 and helper.py:155.
    [GeneratedRegex(@"\[feed\d*\] host spawned", RegexOptions.CultureInvariant)]
    private static partial Regex HostSpawnedLine();

    // chain.py:1625.
    [GeneratedRegex(@"host connected", RegexOptions.CultureInvariant)]
    private static partial Regex HostConnectedLine();

    // chain.py:1628.
    [GeneratedRegex(@"speaks protocol v(?<theirs>\d{1,9}), this (?:add-on|host) v(?<ours>\d{1,9})\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ProtocolMismatchLine();

    // chain.py:1654.
    [GeneratedRegex(@"rejected late add-on registration", RegexOptions.CultureInvariant)]
    private static partial Regex LateRegistrationLine();

    // helper.py:187: the feed's own timeout waiting for the helper.
    [GeneratedRegex(@"\[feed\d*\] host lost: pipe never appeared", RegexOptions.CultureInvariant)]
    private static partial Regex HostLostLine();

    // helper.py:295.
    [GeneratedRegex(@"present probe: 0 presents / \d+ frames fed", RegexOptions.CultureInvariant)]
    private static partial Regex PresentProbeZeroLine();

    // helper.py:296.
    [GeneratedRegex(@"the game kept presenting", RegexOptions.CultureInvariant)]
    private static partial Regex KeptPresentingLine();

    // chain.py:1681: every size the feature was built at.
    [GeneratedRegex(@"building: (?<size>\d+x\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex BuildingLine();
}
