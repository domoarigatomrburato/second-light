using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The 64-bit helper's log, <c>host64\dlss5-feed-host.log</c> (a 32-bit feeder in helper mode; diagnosis.md, "Every log and file the
/// tool reads"): its tail, cut to the helper's last run at its banner, without a block copied from NGX's own log, read as the kinds
/// below. It describes this launch only when its clock ties it to the feed's <c>host spawned</c> (<see cref="HostEvidence.TiedTo"/>).
/// </summary>
internal static partial class HostLog
{
    public const string Reader = "host";

    /// <summary>The helper's folder, beside the exe.</summary>
    public const string Folder = "host64";

    /// <summary>The log's file name, in <see cref="Folder"/>.</summary>
    public const string FileName = "dlss5-feed-host.log";

    /// <summary>How much of the log's end is read.</summary>
    public const int Cap = 150_000;

    /// <summary>helper.py:36: the helper's banner, which starts each of its runs; the tie is timed by it.</summary>
    public static readonly LineKind Banner = LineKind.Of(Reader, "banner", BannerLine());

    /// <summary>helper.py:164: a line of the helper's own; the first stamped one times the tie when the banner is not there.</summary>
    public static readonly LineKind Said = LineKind.Of(Reader, "said", SaidLine(), LineKeep.FirstStamped);

    /// <summary>helper.py:39: Windows' "device removed", <c>[host] Present failed 0x887A0005</c>, as the code.</summary>
    public static readonly LineKind<string> DeviceRemoved = LineKind.Of(Reader, "device-removed", DeviceRemovedLine(), line => Trimmed(line, "code"));

    /// <summary>helper.py:40: <c>[host] neural consumer outcome: ...</c>, as what follows.</summary>
    public static readonly LineKind<string> ConsumerOutcome = LineKind.Of(Reader, "consumer-outcome", ConsumerOutcomeLine(), line => Trimmed(line, "said"));

    /// <summary>helper.py:85: <c>NeuralUplift=0|1</c>, as whether it is on: the last counts.</summary>
    public static readonly LineKind<bool> NeuralUplift = LineKind.Of(Reader, "neural-uplift", NeuralUpliftLine(), line => line.Group("on") != "0");

    /// <summary>helper.py:212: <c>[host] NVSDK_NGX_D3D12_Init -> 0x1 (Success)</c>.</summary>
    public static readonly LineKind NgxInit = LineKind.Of(Reader, "ngx-init", NgxInitLine());

    /// <summary>helper.py:70: <c>[host] DLSS 5 add-on file: &lt;file&gt;</c>, as the file.</summary>
    public static readonly LineKind<string> AddOnFile = LineKind.Of(Reader, "addon-file", AddOnFileLine(), line => Trimmed(line, "file"));

    /// <summary>helper.py:71: <c>[host] DLSS 5 add-on: v&lt;version&gt;</c>, as the version.</summary>
    public static readonly LineKind<string> AddOnVersion = LineKind.Of(Reader, "addon-version", AddOnVersionLine(), line => Trimmed(line, "version"));

    /// <summary>Lines only a runtime that reached the add-on writes.</summary>
    public static readonly LineKind GotRuntime = DecisiveKinds.GotRuntime(Reader);

    /// <summary>The decisive lines, as the helper writes them.</summary>
    public static readonly DecisiveKinds Decisive = new(Reader);

    /// <summary>The kinds the reader declares, the decisive ones included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
        [Banner, Said, DeviceRemoved, ConsumerOutcome, NeuralUplift, NgxInit, AddOnFile, AddOnVersion, GotRuntime, .. Decisive.All];

    /// <summary>The log under the exe's folder <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<HostEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.Read(Path.Join(gameFolder, Folder, FileName), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<HostEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, HostEvidence.Of);

    /// <summary>The helper's last run in <paramref name="text"/>, from its last banner, without NGX's copied block.</summary>
    public static string Session(string text) => FeedLog.WithoutNgxBlock(LogSessions.Last(text, BannerLine()));

    private static string Trimmed(LogLine line, string group) => (line.Group(group) ?? string.Empty).Trim();

    [GeneratedRegex(@"^[\d:.]+\s+dlss5-feed-host\S*\s", RegexOptions.CultureInvariant)]
    private static partial Regex BannerLine();

    [GeneratedRegex(@"^\S+\s+\[host\]", RegexOptions.CultureInvariant)]
    private static partial Regex SaidLine();

    [GeneratedRegex(@"\[host\] Present failed (?<code>0x887A0005)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase)]
    private static partial Regex DeviceRemovedLine();

    [GeneratedRegex(@"\[host\] neural consumer outcome: (?<said>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ConsumerOutcomeLine();

    [GeneratedRegex(@"NeuralUplift=(?<on>\d)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NeuralUpliftLine();

    [GeneratedRegex(@"\[host\] NVSDK_NGX_D3D12_Init -> 0x0*1 \(Success\)", RegexOptions.CultureInvariant)]
    private static partial Regex NgxInitLine();

    [GeneratedRegex(@"\[host\] DLSS 5 add-on file: (?<file>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnFileLine();

    [GeneratedRegex(@"\[host\] DLSS 5 add-on: (?<version>v[\d.]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnVersionLine();
}
