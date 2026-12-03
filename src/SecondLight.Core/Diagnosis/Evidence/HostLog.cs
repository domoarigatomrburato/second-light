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

    public static readonly LineKind Banner = Kind("banner", BannerLine());
    public static readonly LineKind Said = Kind("said", SaidLine());
    public static readonly LineKind DeviceRemoved = Kind("device-removed", DeviceRemovedLine());
    public static readonly LineKind ConsumerOutcome = Kind("consumer-outcome", ConsumerOutcomeLine());
    public static readonly LineKind NeuralUplift = Kind("neural-uplift", NeuralUpliftLine());
    public static readonly LineKind NgxInit = Kind("ngx-init", NgxInitLine());
    public static readonly LineKind AddOnFile = Kind("addon-file", AddOnFileLine());
    public static readonly LineKind AddOnVersion = Kind("addon-version", AddOnVersionLine());
    public static readonly LineKind GotRuntime = DecisiveLines.GotRuntimeFor(Reader);

    /// <summary>The kinds the reader declares, the decisive ones (<see cref="DecisiveLines"/>) included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
        [Banner, Said, DeviceRemoved, ConsumerOutcome, NeuralUplift, NgxInit, AddOnFile, AddOnVersion, GotRuntime, .. DecisiveLines.For(Reader)];

    /// <summary>The log under the exe's folder <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<HostEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.Read(Path.Join(gameFolder, Folder, FileName), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<HostEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, HostEvidence.Of);

    /// <summary>The helper's last run in <paramref name="text"/>, from its last banner, without NGX's copied block.</summary>
    public static string Session(string text) => FeedLog.WithoutNgxBlock(LogSessions.Last(text, BannerLine()));

    private static LineKind Kind(string name, Regex pattern) => new($"{Reader}.{name}", Reader, pattern);

    // helper.py:36: the helper's banner, which starts each of its runs.
    [GeneratedRegex(@"^[\d:.]+\s+dlss5-feed-host\S*\s", RegexOptions.CultureInvariant)]
    private static partial Regex BannerLine();

    // helper.py:164: a line of the helper's own; its first after the banner ties the run to the feed's "host spawned".
    [GeneratedRegex(@"^\S+\s+\[host\]", RegexOptions.CultureInvariant)]
    private static partial Regex SaidLine();

    // helper.py:39: Windows' "device removed".
    [GeneratedRegex(@"\[host\] Present failed (?<code>0x887A0005)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase)]
    private static partial Regex DeviceRemovedLine();

    // helper.py:40.
    [GeneratedRegex(@"\[host\] neural consumer outcome: (?<said>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ConsumerOutcomeLine();

    // helper.py:85: the last one counts.
    [GeneratedRegex(@"NeuralUplift=(?<on>\d)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NeuralUpliftLine();

    // helper.py:212.
    [GeneratedRegex(@"\[host\] NVSDK_NGX_D3D12_Init -> 0x0*1 \(Success\)", RegexOptions.CultureInvariant)]
    private static partial Regex NgxInitLine();

    // helper.py:70.
    [GeneratedRegex(@"\[host\] DLSS 5 add-on file: (?<file>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnFileLine();

    // helper.py:71.
    [GeneratedRegex(@"\[host\] DLSS 5 add-on: (?<version>v[\d.]+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnVersionLine();
}
