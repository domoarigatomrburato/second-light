using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>Whose the standalone add-on's log can be, by the installs the tool made.</summary>
internal enum StandaloneOwner
{
    /// <summary>No other folder holds a standalone install: the log can only be this folder's.</summary>
    OnlyThisFolder,

    /// <summary>Another folder holds a standalone install, so another game may have written the log.</summary>
    OtherInstalls,

    /// <summary>Another folder's record could not be read, so whether it is a standalone install is not known.</summary>
    Unknown,
}

/// <summary>The standalone add-on's log as read, and whose it can be.</summary>
/// <param name="Log">The log, cut to its last session.</param>
/// <param name="Owner">Whose it can be, by the installs the tool made.</param>
/// <param name="AboutThisFolder">
/// Whether it is evidence about this folder: read, the only standalone install the tool made, and written since this install (so
/// never without an install time).
/// </param>
internal sealed record StandaloneReading(LogReading<SessionLines> Log, StandaloneOwner Owner, bool AboutThisFolder);

/// <summary>
/// The standalone add-on's log (diagnosis.md, "Every log and file the tool reads"), <c>%LOCALAPPDATA%\RHI\Logs\standalone-dlssnr.log</c>:
/// one file for every game, read up to 200,000 bytes from its end and cut at its last <c> attached; requested profile=</c> line.
/// </summary>
internal static partial class StandaloneLog
{
    /// <summary>How much of the log is read, from its end.</summary>
    public const int Cap = 200_000;

    private const string Reader = "standalone";

    /// <summary><c>standalone contract ready: ...</c>: the feature set created.</summary>
    public static LineKind ContractReady { get; } = new("standalone.contract-ready", Reader, Contract());

    /// <summary><c>on-present frame N:</c>: a frame through the pipeline.</summary>
    public static LineKind Frame { get; } = new("standalone.frame", Reader, OnPresent());

    /// <summary><c>standalone pipeline FAILED at &lt;stage&gt;</c>: the stage that died.</summary>
    public static LineKind PipelineFailed { get; } = new("standalone.pipeline-failed", Reader, Failed());

    /// <summary><c>required private runtime dependency missing</c>: a runtime file beside the executable is gone.</summary>
    public static LineKind RuntimeMissing { get; } = new("standalone.runtime-missing", Reader, NoRuntime());

    /// <summary><c>NGX core: no _nvngx.dll found</c>: no NGX core in the driver.</summary>
    public static LineKind NoNgxCore { get; } = new("standalone.no-ngx-core", Reader, NoCore());

    /// <summary><c>same-frame VORT optical flow</c>: VORT feeds the network.</summary>
    public static LineKind VortFlow { get; } = new("standalone.vort-flow", Reader, Vort());

    /// <summary><c>zero-motion</c> or <c>fallback guides</c>: the network runs without motion.</summary>
    public static LineKind ZeroMotion { get; } = new("standalone.zero-motion", Reader, NoMotion());

    /// <summary><c>DLSS-G runtime unavailable</c>: no frame generation runtime.</summary>
    public static LineKind FgUnavailable { get; } = new("standalone.fg-unavailable", Reader, FgMissing());

    /// <summary><c>falling back to real frames</c> or <c>frame generation disabled</c>: frame generation failed and was switched off.</summary>
    public static LineKind FgDisabled { get; } = new("standalone.fg-disabled", Reader, FgOff());

    /// <summary><c>native presentation (initialization )?(failed|rejected)</c>: the add-on's own window could not be made.</summary>
    public static LineKind PresentationFailed { get; } = new("standalone.presentation-failed", Reader, Presentation());

    /// <summary><c>waiting for a valid ... shared frame</c>: on Vulkan, no frame handed over yet.</summary>
    public static LineKind WaitingForFrame { get; } = new("standalone.waiting-for-frame", Reader, Waiting());

    /// <summary><c>standalone session ending</c>: the game destroying its graphics device; a fault leaves it last.</summary>
    public static LineKind SessionEnding { get; } = new("standalone.session-ending", Reader, Ending());

    /// <summary><c>clean process shutdown</c>: the process ended in order.</summary>
    public static LineKind CleanShutdown { get; } = new("standalone.clean-shutdown", Reader, Clean());

    /// <summary>Every kind of this reader.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        ContractReady, Frame, PipelineFailed, RuntimeMissing, NoNgxCore, VortFlow, ZeroMotion, FgUnavailable, FgDisabled, PresentationFailed,
        WaitingForFrame, SessionEnding, CleanShutdown,
    ];

    /// <summary>The log's path under <paramref name="folders"/>' local app data, resolved at each call; null when it is not set.</summary>
    public static string? PathIn(HostFolders folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        return folders.LocalAppData is { } local ? Path.Join(local, "RHI", "Logs", "standalone-dlssnr.log") : null;
    }

    /// <summary>
    /// The log, dated against <paramref name="installed"/>, and whose it can be: the folders <paramref name="store"/> knows other than
    /// <paramref name="folder"/>, each asked of <paramref name="records"/> whether it holds a standalone install.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<StandaloneReading> ReadAsync(
        HostFolders folders, string folder, DateTimeOffset? installed, GameStateStore store, IInstallRecords records, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(records);
        var log = LogReading.Of(PathIn(folders) is { } path ? LogText.Read(path, Cap) : LogText.Absent, installed, Evidence);
        StandaloneOwner owner = await OwnerAsync(folder, store, records, cancellationToken);
        bool about = log is { State: LogState.Read, Stale: false } && installed is not null && owner == StandaloneOwner.OnlyThisFolder;
        return new(log, owner, about);
    }

    /// <summary>The evidence in <paramref name="text"/>, a log as read, cut to its last session.</summary>
    public static SessionLines Evidence(string text) => SessionLines.Of(LogSessions.Last(text, Attached()), Kinds);

    /// <summary>The frame number a <see cref="Frame"/> line names.</summary>
    public static int? FrameNumber(LogLine line) =>
        int.TryParse(line.Match.Groups["frame"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int frame) ? frame : null;

    /// <summary>The stage a <see cref="PipelineFailed"/> line names, or the contract a <see cref="ContractReady"/> line describes.</summary>
    public static string Detail(LogLine line) => line.Match.Groups["detail"].Value.Trim();

    // Whose the log can be: an unreadable record among the others leaves it unknown.
    private static async Task<StandaloneOwner> OwnerAsync(string folder, GameStateStore store, IInstallRecords records, CancellationToken cancellationToken)
    {
        string here = GameIdentity.Of(folder).Key;
        StandaloneOwner owner = StandaloneOwner.OnlyThisFolder;
        foreach (string other in store.Folders().Where(other => GameIdentity.Of(other).Key != here))
        {
            RecordedInstall? recorded = await records.FindAsync(other, cancellationToken);
            if (recorded is { State: InstallState.Unreadable })
            {
                owner = StandaloneOwner.Unknown;
            }
            else if (IsStandalone(recorded))
            {
                return StandaloneOwner.OtherInstalls;
            }
        }

        return owner;
    }

    private static bool IsStandalone(RecordedInstall? recorded) =>
        recorded?.Record?.Route is { ValueKind: JsonValueKind.String } route && route.GetString() == RouteId.Standalone.Id();

    [GeneratedRegex(" attached; requested profile=", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Attached();

    [GeneratedRegex("standalone contract ready: (?<detail>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Contract();

    [GeneratedRegex(@"on-present frame (?<frame>\d+):", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex OnPresent();

    [GeneratedRegex("standalone pipeline FAILED at (?<detail>.+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Failed();

    [GeneratedRegex("required private runtime dependency missing", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NoRuntime();

    [GeneratedRegex("NGX core: no _nvngx.dll found", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NoCore();

    [GeneratedRegex("same-frame VORT optical flow", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Vort();

    [GeneratedRegex("zero-motion|fallback guides", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NoMotion();

    [GeneratedRegex("DLSS-G runtime unavailable", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FgMissing();

    [GeneratedRegex("falling back to real frames|frame generation disabled", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FgOff();

    [GeneratedRegex("native presentation (?:initialization )?(?:failed|rejected)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Presentation();

    [GeneratedRegex("waiting for a valid .*shared frame", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Waiting();

    [GeneratedRegex("standalone session ending", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Ending();

    [GeneratedRegex("clean process shutdown", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Clean();
}
