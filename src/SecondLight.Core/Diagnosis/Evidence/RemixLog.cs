using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>The Remix runtime's log as read.</summary>
/// <param name="Runtime">The <c>.trex</c> runtime folder found under the install folder; null when there is none, and then no log is read.</param>
/// <param name="Log">The log, its whole tail; <see cref="LogState.Missing"/> without a runtime.</param>
internal sealed record RemixReading(string? Runtime, LogReading<SessionLines> Log);

/// <summary>
/// The RTX Remix runtime's log (diagnosis.md, "Every log and file the tool reads"): <c>rtx-remix\logs\remix-dxvk.log</c> in the
/// folder Remix runs from, the <c>.trex</c> runtime's parent, read up to 300,000 bytes from its end, the whole tail one session.
/// The phrases are the community runtimes' own (Kim2091's fork, and lunks' runtime the swap installs).
/// </summary>
internal static partial class RemixLog
{
    /// <summary>How much of the log is read, from its end.</summary>
    public const int Cap = 300_000;

    private const string Reader = "remix";

    /// <summary><c>[DLSS-NR] Loaded ...nvngx_dlssnr.dll</c>: the runtime loaded the model from the <c>.trex</c> folder.</summary>
    public static LineKind DlssnrLoaded { get; } = new("remix.dlssnr-loaded", Reader, Loaded());

    /// <summary><c>NVIDIA DLSS-NR snippet loaded from</c>: lunks' runtime loaded the snippet.</summary>
    public static LineKind SnippetLoaded { get; } = new("remix.snippet-loaded", Reader, SnippetFrom());

    /// <summary><c>[DLSS-NR] Snippet initialized</c>.</summary>
    public static LineKind SnippetInitialized { get; } = new("remix.snippet-initialized", Reader, Initialized());

    /// <summary><c>[DLSS-NR] Created the &lt;name&gt; feature (id N, preset P)[ at WxH]</c>: the neural pass is running.</summary>
    public static LineKind FeatureCreated { get; } = new("remix.feature-created", Reader, Created());

    /// <summary><c>NVIDIA DLSS-NR evaluated (count=N</c>: frames the pass evaluated.</summary>
    public static LineKind FramesEvaluated { get; } = new("remix.frames-evaluated", Reader, Evaluated());

    /// <summary>One of the runtimes' failure phrases; NGX's reason follows on the line.</summary>
    public static LineKind Failure { get; } = new("remix.failure", Reader, Failed());

    /// <summary><c>NVIDIA DLSS-NR skipped: &lt;why&gt;</c>: the pass skipped its frames.</summary>
    public static LineKind FramesSkipped { get; } = new("remix.frames-skipped", Reader, Skipped());

    /// <summary><c>NVIDIA DLSS-NR inactive:</c>: the pass is switched off.</summary>
    public static LineKind Inactive { get; } = new("remix.inactive", Reader, InactiveLine());

    /// <summary>Any line under the <c>[DLSS-NR]</c> tag: the runtime knows the pass.</summary>
    public static LineKind DlssnrLine { get; } = new("remix.dlssnr-line", Reader, Tagged());

    /// <summary>Every kind of this reader.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
        [DlssnrLoaded, SnippetLoaded, SnippetInitialized, FeatureCreated, FramesEvaluated, Failure, FramesSkipped, Inactive, DlssnrLine];

    /// <summary>The runtime under <paramref name="folder"/> and its log, dated against <paramref name="installed"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static RemixReading Read(string folder, DateTimeOffset? installed, CancellationToken cancellationToken)
    {
        string? runtime = RemixRuntime.Find([folder], new SharedListings(), cancellationToken);
        LogText log = runtime is null ? LogText.Absent : LogText.Read(LogPath(runtime), Cap);
        return new(runtime, LogReading.Of(log, installed, Evidence));
    }

    /// <summary>The log of the runtime in <paramref name="runtime"/>, a <c>.trex</c> folder: in the folder Remix runs from, its parent.</summary>
    public static string LogPath(string runtime) => Path.Join(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(runtime)), "rtx-remix", "logs", "remix-dxvk.log");

    /// <summary>The evidence in <paramref name="text"/>, the log as read, whole.</summary>
    public static SessionLines Evidence(string text) => SessionLines.Of(text, Kinds);

    /// <summary>The feature's name, id, preset and size (null when the line names none) a <see cref="FeatureCreated"/> line names.</summary>
    public static (string Name, int Id, int Preset, PixelSize? Size) Feature(LogLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        Match match = line.Match;
        return (match.Groups["name"].Value.Trim(), Number(match.Groups["id"].Value) ?? 0, Number(match.Groups["preset"].Value) ?? 0, PixelSize.Parse(match.Groups["size"].Value));
    }

    /// <summary>The frames a <see cref="FramesEvaluated"/> line counts; null for a count too large to be one.</summary>
    public static int? Evaluated(LogLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Number(line.Match.Groups["count"].Value);
    }

    private static int? Number(string digits) => int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : null;

    [GeneratedRegex(@"\[DLSS-NR\] Loaded .*nvngx_dlssnr\.dll", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Loaded();

    [GeneratedRegex("NVIDIA DLSS-NR snippet loaded from ", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex SnippetFrom();

    [GeneratedRegex(@"\[DLSS-NR\] Snippet initialized", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Initialized();

    [GeneratedRegex(@"\[DLSS-NR\] Created the (?<name>[\w ]+) feature \(id (?<id>\d+), preset (?<preset>\d+)\)(?: at (?<size>\S+))?", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Created();

    [GeneratedRegex(@"NVIDIA DLSS-NR evaluated \(count=(?<count>\d+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Evaluated();

    [GeneratedRegex(
        @"nvngx_dlssnr\.dll could not be loaded|nvngx_dlssnr\.dll was not found|nvngx_dlssnr\.dll not found|nvngx_dlssnr\.dll does not export the Vulkan NGX entry points"
        + @"|snippet failed to load|the caller check could not be bypassed|\[DLSS-NR\] Failed to create the Neural Uplift feature|NVIDIA DLSS-NR not available:"
        + @"|NVSDK_NGX_VULKAN_Init_Ext failed for DLSS-NR:|AllocateParameters failed for DLSS-NR:|Failed to create DLSS-NR feature:"
        + @"|NVSDK_NGX_VULKAN_EvaluateFeature failed for DLSS-NR:|does not export the full NVSDK_NGX_VULKAN_\* surface",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Failed();

    [GeneratedRegex("NVIDIA DLSS-NR skipped: (?<why>.*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Skipped();

    [GeneratedRegex("NVIDIA DLSS-NR inactive:", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex InactiveLine();

    [GeneratedRegex(@"\[DLSS-NR\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Tagged();
}
