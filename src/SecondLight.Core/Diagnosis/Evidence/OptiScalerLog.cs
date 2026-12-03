using System.Text.RegularExpressions;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// OptiScaler's log (diagnosis.md, "Every log and file the tool reads"): <c>OptiScaler.log</c> beside the executable, else the newest
/// <c>Logs\*.log</c>, read up to 400,000 bytes from its end and cut to its last run, which starts where the clock jumps back more
/// than a minute. OptiScaler writes no banner, and several threads write the file, so a small step back is ordinary.
/// </summary>
internal static partial class OptiScalerLog
{
    /// <summary>How much of the log is read, from its end.</summary>
    public const int Cap = 400_000;

    /// <summary>The log OptiScaler writes beside itself.</summary>
    public const string FileName = "OptiScaler.log";

    private const string Reader = "optiscaler";

    // OptiScaler's own log folder, in the install folder.
    private const string LogsFolder = "Logs";

    // A run starts where the clock goes back this far, unless it wrapped past midnight: from the day's last 300 s to its first 300 s.
    private const int JumpSeconds = 60;
    private const int LateSeconds = 86_100;
    private const int EarlySeconds = 300;

    // The guards a line of the model's work passes: a neural-rendering line, not a setting, not one saying it did nothing, and not a
    // failure (a failure word outside a note).
    private const string Work =
        @"^(?=.*(?:DLSS-NR|(?i:dlssnr)))(?!.*DlssNr\.\w+:)(?!.*(?i:skip|fail|refus|abort|cancel|no motion))"
        + @"(?!(?=.*(?:create failed|unavailable|did not run|not found beside|would not load|disabling for this session|refused))(?!.*(?:NR diagnostic|falling back)))";

    // Every line of the model's work names it: a line without either spelling is not tried against those kinds' patterns.
    private static readonly LineGate _work = new("DLSS-NR", "dlssnr");

    /// <summary><c>DLSS-NR running at WxH</c>: the model created at a size.</summary>
    public static readonly LineKind<PixelSize?> NrRunning = LineKind.Of(Reader, "nr-running", Running(), line => PixelSize.Parse(line.Group("size")), gate: _work);

    /// <summary><c>DLSS-NR cost|elapsed: X ms total[ = | , Y ms model]</c>: a timing of the model's work.</summary>
    public static readonly LineKind<(double? Total, double? Model)> NrTiming = LineKind.Of(Reader, "nr-timing", Timing(), line => (LogNumbers.Decimal(line.Group("total")), LogNumbers.Decimal(line.Group("model"))), gate: _work);

    /// <summary><c>DLSS-NR finished picture: N frames</c>, N above 0.</summary>
    public static readonly LineKind<long?> NrFinished = LineKind.Of(Reader, "nr-finished", Finished(), line => LogNumbers.Whole(line.Group("frames")), gate: _work);

    /// <summary>A neural-rendering line with a failure word, not a note that only names one, not a skipped frame.</summary>
    public static readonly LineKind NrFailure = LineKind.Of(Reader, "nr-failure", Failure(), gate: _work);

    /// <summary><c>did not run ... this frame</c>: one frame skipped, which a session that drew outlives.</summary>
    public static readonly LineKind NrFrameSkipped = LineKind.Of(Reader, "nr-frame-skipped", FrameSkipped(), gate: _work);

    /// <summary><c>DlssNr.&lt;key&gt;:</c>, a setting echoed at start-up: what was asked for, not what happened.</summary>
    public static readonly LineKind NrSetting = LineKind.Of(Reader, "nr-setting", Setting());

    /// <summary><c>forwarder loaded</c>: OptiScaler found the neural-rendering forwarder.</summary>
    public static readonly LineKind ForwarderLoaded = LineKind.Of(Reader, "forwarder-loaded", Forwarder());

    /// <summary>A line showing the game's FSR or XeSS calls reached OptiScaler.</summary>
    public static readonly LineKind InputSeen = LineKind.Of(Reader, "input-seen", InputSeenLine());

    /// <summary><c>libxess.dll not found!</c> or <c>disabling FSR2 hooks!</c>: nothing OptiScaler can hook.</summary>
    public static readonly LineKind InputNever = LineKind.Of(Reader, "input-never", InputNeverLine());

    /// <summary><c>Vulkan is creating swapchain</c>: the game draws with Vulkan.</summary>
    public static readonly LineKind VulkanSwapchain = LineKind.Of(Reader, "vulkan-swapchain", Vulkan());

    /// <summary><c>Original present result: &lt;8 hex&gt;</c>: the game's own Present answering OptiScaler's swapchain.</summary>
    public static readonly LineKind<string> PresentResult = LineKind.Of(Reader, "present-result", Present(), line => (line.Group("code") ?? string.Empty).ToUpperInvariant());

    /// <summary><c>dlfgPresent ... present failed</c>: a Present failed in the game's frame generation.</summary>
    public static readonly LineKind FgPresentFailed = LineKind.Of(Reader, "fg-present-failed", FgPresent());

    /// <summary><c>[writeMiniDump] Exception detected</c>: Streamline's crash handler, with its <c>][&lt;n&gt;s:</c> offset when written.</summary>
    public static readonly LineKind<long?> MiniDump = LineKind.Of(Reader, "minidump", Dump(), line => LogNumbers.Whole(line.Group("seconds")));

    /// <summary><c>DLL_PROCESS_DETACH</c> or <c>Unloading OptiScaler</c>: OptiScaler unloading, which a faulting process never writes.</summary>
    public static readonly LineKind Unload = LineKind.Of(Reader, "unload", Unloading());

    /// <summary><c>TryDestroyNGXParameters</c>: the game handing back its NGX parameters (at start-up too).</summary>
    public static readonly LineKind NgxParametersDestroyed = LineKind.Of(Reader, "ngx-parameters-destroyed", ParametersDestroyed());

    /// <summary><c>ReleaseFeature</c>: the game releasing its DLSS feature.</summary>
    public static readonly LineKind FeatureReleased = LineKind.Of(Reader, "feature-released", Released());

    /// <summary>Every kind of this reader.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        NrRunning, NrTiming, NrFinished, NrFailure, NrFrameSkipped, NrSetting, ForwarderLoaded, InputSeen, InputNever, VulkanSwapchain,
        PresentResult, FgPresentFailed, MiniDump, Unload, NgxParametersDestroyed, FeatureReleased,
    ];

    /// <summary>
    /// The log of the install in <paramref name="folder"/>: <c>OptiScaler.log</c> there, else the newest <c>Logs\*.log</c>; null when
    /// there is neither, or no <c>Logs</c> folder.
    /// </summary>
    /// <exception cref="IOException">Whether there is a log cannot be told: the log beside the exe, or the <c>Logs</c> folder, cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The same, refused.</exception>
    public static string? Find(string folder)
    {
        string beside = Path.Join(folder, FileName);
        switch (DrivePaths.PresenceOf(beside))
        {
            case FilePresence.Present:
                return beside;
            case FilePresence.Unknown:
                throw new IOException($"Whether {beside} is there cannot be told.");
        }

        try
        {
            return new DirectoryInfo(Path.Join(folder, LogsFolder)).EnumerateFiles("*.log").MaxBy(file => file.LastWriteTimeUtc)?.FullName;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (IOException) when (DrivePaths.PresenceOf(Path.Join(folder, LogsFolder)) == FilePresence.Present)
        {
            // A file where the folder would be: there is no Logs folder.
            return null;
        }
    }

    /// <summary>
    /// The log of the install in <paramref name="folder"/>, read and cut to its last run, dated against <paramref name="installed"/>;
    /// unreadable when whether there is one cannot be told.
    /// </summary>
    public static LogReading<SessionLines> Read(string folder, DateTimeOffset? installed)
    {
        LogText log;
        try
        {
            log = Find(folder) is { } path ? LogText.Read(path, Cap) : LogText.Absent;
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            log = LogText.Refused;
        }

        return Read(log, installed);
    }

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<SessionLines> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, Evidence);

    /// <summary>The evidence in <paramref name="text"/>, a log as read, cut to its last run.</summary>
    public static SessionLines Evidence(string text) => SessionLines.Of(LastRun(text), Kinds);

    /// <summary>
    /// <paramref name="text"/> from the last line whose clock is more than 60 s behind the stamped line before it, unless the clock
    /// wrapped past midnight; the whole text when there is none.
    /// </summary>
    public static string LastRun(string text)
    {
        int cut = 0;
        int? previous = null;
        int start = 0;
        foreach (string line in text.Split('\n'))
        {
            if (LogClock.Stamp(line) is { } stamp)
            {
                int now = (int)stamp.TotalSeconds;
                if (previous is { } before && now < before - JumpSeconds && !(before > LateSeconds && now < EarlySeconds))
                {
                    cut = start;
                }

                previous = now;
            }

            start += line.Length + 1;
        }

        return text[cut..];
    }

    [GeneratedRegex(Work + @".*running at (?<size>\d+[xX]\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Running();

    [GeneratedRegex(Work + @".*DLSS-NR\b.*?\b(?:cost|elapsed):\s*(?<total>\d+(?:[.,]\d+)?)\s*ms total(?:\s*(?:=|,)\s*(?<model>\d+(?:[.,]\d+)?)\s*ms model)?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Timing();

    [GeneratedRegex(Work + @".*finished picture:\s*(?<frames>[1-9]\d*) frames", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Finished();

    [GeneratedRegex(
        @"^(?=.*(?:DLSS-NR|(?i:dlssnr)))(?!.*(?:NR diagnostic|falling back))(?!.*did not run.*this frame).*(?:create failed|unavailable|did not run|not found beside|would not load|disabling for this session|refused)",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Failure();

    [GeneratedRegex(@"^(?=.*(?:DLSS-NR|(?i:dlssnr)))(?!.*(?:NR diagnostic|falling back)).*did not run.*this frame", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FrameSkipped();

    [GeneratedRegex(@"DlssNr\.\w+:", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Setting();

    [GeneratedRegex("forwarder loaded", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Forwarder();

    [GeneratedRegex(@"context created|hk_ffxFsr2|hk_ffxFsr3|hk_ffxCreateContext|hk_xess|XeSS Version:|libxess\.dll found", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex InputSeenLine();

    [GeneratedRegex(@"libxess\.dll not found!|disabling FSR2 hooks!", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex InputNeverLine();

    [GeneratedRegex("Vulkan is creating swapchain", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Vulkan();

    [GeneratedRegex(@"Original present result:\s*(?<code>[0-9A-Fa-f]{8})(?![0-9A-Fa-f])", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Present();

    [GeneratedRegex(@"dlfgPresent.*(?i:present failed)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FgPresent();

    [GeneratedRegex(@"^(?:.*?\]\[(?<seconds>\d+)s:)?.*\[writeMiniDump\] Exception detected", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Dump();

    [GeneratedRegex("DLL_PROCESS_DETACH|Unloading OptiScaler", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Unloading();

    [GeneratedRegex("TryDestroyNGXParameters", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ParametersDestroyed();

    [GeneratedRegex("ReleaseFeature", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Released();
}
