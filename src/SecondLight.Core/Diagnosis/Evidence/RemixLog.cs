using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>The feature a <c>[DLSS-NR] Created the &lt;name&gt; feature (id N, preset P)[ at WxH]</c> line names.</summary>
/// <param name="Name">The feature's name.</param>
/// <param name="Id">Its id; null for a number too large to be one.</param>
/// <param name="Preset">Its preset; null for a number too large to be one.</param>
/// <param name="Size">Its size, or null when the line names none.</param>
internal sealed record RemixFeature(string Name, long? Id, long? Preset, PixelSize? Size);

/// <summary>
/// The RTX Remix runtime's log (diagnosis.md, "Every log and file the tool reads"): <c>rtx-remix\logs\remix-dxvk.log</c> in the
/// folder Remix runs from, the <c>.trex</c> runtime's parent, read up to 300,000 bytes from its end, the whole tail one session.
/// The phrases are the community runtimes' own (Kim2091's fork, and lunks' runtime the swap installs).
/// </summary>
internal static partial class RemixLog
{
    /// <summary>How much of the log is read, from its end.</summary>
    public const int Cap = 300_000;

    /// <summary>The log's file name, in the runtime's <c>rtx-remix\logs</c> folder.</summary>
    public const string FileName = "remix-dxvk.log";

    private const string Reader = "remix";

    /// <summary><c>[DLSS-NR] Loaded ...nvngx_dlssnr.dll</c>: the runtime loaded the model from the <c>.trex</c> folder.</summary>
    public static readonly LineKind DlssnrLoaded = LineKind.Of(Reader, "dlssnr-loaded", Loaded());

    /// <summary><c>NVIDIA DLSS-NR snippet loaded from</c>: lunks' runtime loaded the snippet.</summary>
    public static readonly LineKind SnippetLoaded = LineKind.Of(Reader, "snippet-loaded", SnippetFrom());

    /// <summary><c>[DLSS-NR] Snippet initialized</c>.</summary>
    public static readonly LineKind SnippetInitialized = LineKind.Of(Reader, "snippet-initialized", Initialized());

    /// <summary><c>[DLSS-NR] Created the &lt;name&gt; feature (id N, preset P)[ at WxH]</c>: the neural pass is running.</summary>
    public static readonly LineKind<RemixFeature> FeatureCreated = LineKind.Of(Reader, "feature-created", Created(), Feature);

    /// <summary><c>NVIDIA DLSS-NR evaluated (count=N</c>: frames the pass evaluated.</summary>
    public static readonly LineKind<long?> FramesEvaluated = LineKind.Of(Reader, "frames-evaluated", Evaluated(), line => LogNumbers.Whole(line.Group("count")));

    /// <summary>One of the runtimes' failure phrases; NGX's reason follows on the line.</summary>
    public static readonly LineKind Failure = LineKind.Of(Reader, "failure", Failed());

    /// <summary><c>NVIDIA DLSS-NR skipped: &lt;why&gt;</c>: the pass skipped its frames.</summary>
    public static readonly LineKind<string> FramesSkipped = LineKind.Of(Reader, "frames-skipped", Skipped(), line => (line.Group("why") ?? string.Empty).Trim());

    /// <summary><c>NVIDIA DLSS-NR inactive:</c>: the pass is switched off.</summary>
    public static readonly LineKind Inactive = LineKind.Of(Reader, "inactive", InactiveLine());

    /// <summary>Any line under the <c>[DLSS-NR]</c> tag: the runtime knows the pass.</summary>
    public static readonly LineKind DlssnrLine = LineKind.Of(Reader, "dlssnr-line", Tagged());

    /// <summary>Every kind of this reader.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
        [DlssnrLoaded, SnippetLoaded, SnippetInitialized, FeatureCreated, FramesEvaluated, Failure, FramesSkipped, Inactive, DlssnrLine];

    /// <summary>
    /// The log of the runtime in <paramref name="runtime"/>, the <c>.trex</c> folder the folder's reader found
    /// (<see cref="FolderEvidence.RemixRuntime"/>), dated against <paramref name="installed"/>; missing without a runtime.
    /// </summary>
    public static LogReading<SessionLines> Read(string? runtime, DateTimeOffset? installed) =>
        Read(runtime is null ? LogText.Absent : LogText.Read(LogPath(runtime), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<SessionLines> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, Evidence);

    /// <summary>The log of the runtime in <paramref name="runtime"/>, a <c>.trex</c> folder: in the folder Remix runs from, its parent.</summary>
    public static string LogPath(string runtime) => Path.Join(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(runtime)), "rtx-remix", "logs", FileName);

    /// <summary>The evidence in <paramref name="text"/>, the log as read, whole.</summary>
    public static SessionLines Evidence(string text) => SessionLines.Of(text, Kinds);

    private static RemixFeature Feature(LogLine line) =>
        new((line.Group("name") ?? string.Empty).Trim(), LogNumbers.Whole(line.Group("id")), LogNumbers.Whole(line.Group("preset")), PixelSize.Parse(line.Group("size")));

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
