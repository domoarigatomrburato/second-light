using System.Text.RegularExpressions;
using SecondLight.Core.Install;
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

    /// <summary>This folder's own record is not a standalone install: the log is not its own.</summary>
    NotThisFolder,

    /// <summary>
    /// A record could not be read, or the tool's list of folders is incomplete, and no other folder is known to hold a standalone
    /// install: whose the log is is not known.
    /// </summary>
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

    /// <summary>The log's file name, in <c>%LOCALAPPDATA%\RHI\Logs</c>.</summary>
    public const string FileName = "standalone-dlssnr.log";

    private const string Reader = "standalone";

    /// <summary><c>standalone contract ready: ...</c>: the feature set created, as the contract it describes.</summary>
    public static readonly LineKind<string> ContractReady = LineKind.Of(Reader, "contract-ready", Contract(), Detail);

    /// <summary><c>on-present frame N:</c>: a frame through the pipeline, as its number; null for a number too large to be one.</summary>
    public static readonly LineKind<long?> Frame = LineKind.Of(Reader, "frame", OnPresent(), line => LogNumbers.Whole(line.Group("frame")));

    /// <summary><c>standalone pipeline FAILED at &lt;stage&gt;</c>: the stage that died, as its name.</summary>
    public static readonly LineKind<string> PipelineFailed = LineKind.Of(Reader, "pipeline-failed", Failed(), Detail);

    /// <summary><c>required private runtime dependency missing</c>: a runtime file beside the executable is gone.</summary>
    public static readonly LineKind RuntimeMissing = LineKind.Of(Reader, "runtime-missing", NoRuntime());

    /// <summary><c>NGX core: no _nvngx.dll found</c>: no NGX core in the driver.</summary>
    public static readonly LineKind NoNgxCore = LineKind.Of(Reader, "no-ngx-core", NoCore());

    /// <summary><c>same-frame VORT optical flow</c>: VORT feeds the network.</summary>
    public static readonly LineKind VortFlow = LineKind.Of(Reader, "vort-flow", Vort());

    /// <summary><c>zero-motion</c> or <c>fallback guides</c>: the network runs without motion.</summary>
    public static readonly LineKind ZeroMotion = LineKind.Of(Reader, "zero-motion", NoMotion());

    /// <summary><c>DLSS-G runtime unavailable</c>: no frame generation runtime.</summary>
    public static readonly LineKind FgUnavailable = LineKind.Of(Reader, "fg-unavailable", FgMissing());

    /// <summary><c>falling back to real frames</c> or <c>frame generation disabled</c>: frame generation failed and was switched off.</summary>
    public static readonly LineKind FgDisabled = LineKind.Of(Reader, "fg-disabled", FgOff());

    /// <summary><c>native presentation (initialization )?(failed|rejected)</c>: the add-on's own window could not be made.</summary>
    public static readonly LineKind PresentationFailed = LineKind.Of(Reader, "presentation-failed", Presentation());

    /// <summary><c>waiting for a valid ... shared frame</c>: on Vulkan, no frame handed over yet.</summary>
    public static readonly LineKind WaitingForFrame = LineKind.Of(Reader, "waiting-for-frame", Waiting());

    /// <summary><c>standalone session ending</c>: the game destroying its graphics device; a fault leaves it last.</summary>
    public static readonly LineKind SessionEnding = LineKind.Of(Reader, "session-ending", Ending());

    /// <summary><c>clean process shutdown</c>: the process ended in order.</summary>
    public static readonly LineKind CleanShutdown = LineKind.Of(Reader, "clean-shutdown", Clean());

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
        return folders.LocalAppData is { } local ? Path.Join(local, "RHI", "Logs", FileName) : null;
    }

    /// <summary>
    /// The log, dated against <paramref name="installed"/>, and whose it can be: the folders <paramref name="store"/> knows other than
    /// <paramref name="folder"/>, each asked of <paramref name="records"/> whether it holds a standalone install.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static Task<EvidenceReading<StandaloneReading>> ReadAsync(
        HostFolders folders, string folder, DateTimeOffset? installed, GameStateStore store, IInstallRecords records, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(records);
        return EvidenceReading.OfAsync(async () =>
            Read(PathIn(folders) is { } path ? LogText.Read(path, Cap) : LogText.Absent, installed, await StandaloneOwners.OfAsync(folder, store, records, cancellationToken)));
    }

    /// <summary><paramref name="log"/> as this reader reads it, dated against <paramref name="installed"/>, with whose it can be.</summary>
    public static StandaloneReading Read(LogText log, DateTimeOffset? installed, StandaloneOwner owner)
    {
        var read = LogReading.Of(log, installed, Evidence);
        return new(read, owner, read is { State: LogState.Read, Age: LogAge.SinceInstall } && owner == StandaloneOwner.OnlyThisFolder);
    }

    /// <summary>The evidence in <paramref name="text"/>, a log as read, cut to its last session.</summary>
    public static SessionLines Evidence(string text) => SessionLines.Of(Session(text), Kinds);

    /// <summary>The last session of <paramref name="text"/>: from the last line that says the add-on attached.</summary>
    public static string Session(string text) => LogSessions.Last(text, Attached());

    private static string Detail(LogLine line) => (line.Group("detail") ?? string.Empty).Trim();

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

/// <summary>Whose the standalone add-on's log can be, by the installs the tool made.</summary>
internal static class StandaloneOwners
{
    // Whose the log can be: another standalone install wins; else an unreadable record or an incomplete list leaves it unknown; else
    // it is this folder's only when this folder's own record is the standalone route.
    public static async Task<StandaloneOwner> OfAsync(string folder, GameStateStore store, IInstallRecords records, CancellationToken cancellationToken)
    {
        var here = GameIdentity.Of(folder);
        StoreListing listing = store.Listing();
        bool known = listing.Complete;
        foreach (string other in listing.Folders.Where(other => GameIdentity.Of(other).Key != here.Key))
        {
            RecordedInstall? recorded = await records.FindAsync(other, cancellationToken);
            if (IsStandalone(recorded))
            {
                return StandaloneOwner.OtherInstalls;
            }

            known &= recorded is not { State: InstallState.Unreadable };
        }

        RecordedInstall? own = await records.FindAsync(here.Folder, cancellationToken);
        return !known || own is { State: InstallState.Unreadable } ? StandaloneOwner.Unknown
            : IsStandalone(own) ? StandaloneOwner.OnlyThisFolder
            : StandaloneOwner.NotThisFolder;
    }

    private static bool IsStandalone(RecordedInstall? recorded) => recorded?.Record is { } record && InstallReplay.Read(record).Known?.Route == RouteId.Standalone;
}
