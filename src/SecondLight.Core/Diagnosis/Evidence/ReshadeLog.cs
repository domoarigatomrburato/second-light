using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>An add-on ReShade registered: <c>Registered add-on "&lt;name&gt;" v&lt;version&gt;</c>.</summary>
internal sealed record AddOn(string Name, string Version);

/// <summary>An add-on speaking in ReShade.log under its name: <c>| WARN  | [&lt;name&gt;] ...</c>; one that speaks is loaded.</summary>
/// <param name="Name">The name in brackets.</param>
/// <param name="Level">INFO, WARN, ERROR or DEBUG.</param>
internal sealed record AddOnVoice(string Name, string Level);

/// <summary>A file ReShade failed to compile or load.</summary>
/// <param name="Compile">It failed to compile, else to load.</param>
/// <param name="File">The file's name (<c>DLSS5_Feed.fx</c>), or the start of what the line names when it names no file.</param>
internal sealed record ShaderFailure(bool Compile, string File);

/// <summary>
/// ReShade's own log, <c>ReShade.log</c> beside the exe (diagnosis.md, "Every log and file the tool reads"): its tail, cut to the
/// last session, read as the kinds below. The neural-upstream add-on (<c>[NRPRE]</c>, <see cref="UpstreamLines"/>) and GITC-Uplift
/// (<see cref="UpliftLines"/>) write their runs here too, and an add-on's voice carries the decisive lines (<see cref="Decisive"/>).
/// </summary>
internal static partial class ReshadeLog
{
    public const string Reader = "reshade";

    /// <summary>The log's file name, beside the exe.</summary>
    public const string FileName = "ReShade.log";

    /// <summary>The previous session's log, which ReShade renames its log to when it starts again.</summary>
    public const string PreviousFileName = FileName + "1";

    /// <summary>How much of the log's end is read.</summary>
    public const int Cap = 250_000;

    /// <summary>model.py:306: ReShade's first line, <c>Initializing crosire's ReShade</c>: the session is whole.</summary>
    public static readonly LineKind Started = LineKind.Of(Reader, "started", StartedLine());

    /// <summary>chain.py:1075: which add-ons loaded, with their versions.</summary>
    public static readonly LineKind<AddOn> AddOnRegistered = LineKind.Of(Reader, "addon-registered", AddOnRegisteredLine(), line => new AddOn(Text(line, "name"), Text(line, "version")), LineKeep.All);

    /// <summary>chain.py:1283: ReShade's own d3d9.dll loaded, as a proxy, from this path (a Windows path, as written).</summary>
    public static readonly LineKind<string> ProxyLoaded = LineKind.Of(Reader, "proxy-loaded", ProxyLoadedLine(), line => Text(line, "path"));

    /// <summary>chain.py:1064: the app made a Direct3D 9 device.</summary>
    public static readonly LineKind D3d9Device = LineKind.Of(Reader, "d3d9-device", D3d9DeviceLine());

    /// <summary>chain.py:1064 and 1371: a DXGI swap chain.</summary>
    public static readonly LineKind CreateSwapChain = LineKind.Of(Reader, "create-swapchain", CreateSwapChainLine());

    /// <summary>chain.py:1372: ReShade presented.</summary>
    public static readonly LineKind Presenting = LineKind.Of(Reader, "presenting", PresentingLine());

    /// <summary>chain.py:1373: a Vulkan swap chain.</summary>
    public static readonly LineKind VulkanSwapchain = LineKind.Of(Reader, "vulkan-swapchain", VulkanSwapchainLine());

    /// <summary>chain.py:1370: ReShade's <c>Exiting</c>.</summary>
    public static readonly LineKind Exiting = LineKind.Of(Reader, "exiting", ExitingLine());

    /// <summary>evidence.py:1934: every <c>Failed to compile|load</c>, essential or not: the diagnosis sorts them by the route's shaders.</summary>
    public static readonly LineKind<ShaderFailure> ShaderFailed = LineKind.Of(Reader, "shader-failed", ShaderFailedLine(), Failure, LineKeep.All);

    /// <summary>chain.py:2073: <c>vtable::Hook(Failed to find NVSDK_NGX_*_EvaluateFeature*</c>, as the entry point.</summary>
    public static readonly LineKind<string> HookFailed = LineKind.Of(Reader, "hook-failed", HookFailedLine(), line => Text(line, "entry"));

    /// <summary>chain.py:2078: <c>vtable::Hook(NVSDK_NGX_*_EvaluateFeature* ... hooked</c>.</summary>
    public static readonly LineKind Hooked = LineKind.Of(Reader, "hooked", HookedLine());

    /// <summary>chain.py:1469: an add-on said it runs an <c>untested build</c>.</summary>
    public static readonly LineKind UntestedBuild = LineKind.Of(Reader, "untested-build", UntestedBuildLine());

    /// <summary>chain.py:1475: ReShade's <c>focus window is the desktop window</c>.</summary>
    public static readonly LineKind DesktopFocus = LineKind.Of(Reader, "desktop-focus", DesktopFocusLine());

    /// <summary>chain.py:576 and 1392: an add-on speaking under its name.</summary>
    public static readonly LineKind<AddOnVoice> Voice = LineKind.Of(Reader, "voice", VoiceLine(), line => new AddOnVoice(Text(line, "name").Trim(), Text(line, "level")), LineKeep.All);

    /// <summary>model.py:664: a word that says ReShade got further than starting (an add-on, a redirect, a runtime, a swap chain...).</summary>
    public static readonly LineKind GotGoing = LineKind.Of(Reader, "got-going", GotGoingLine());

    /// <summary>A line with ReShade's own stamp, <c>hh:mm:ss:mmm [pid]</c>: the session's first and last give its length.</summary>
    public static readonly LineKind Stamped = LineKind.Of(Reader, "stamped", StampedLine(), LineKeep.FirstAndNewest(1));

    /// <summary>routes.py:1106: ReShade shutting down in order.</summary>
    public static readonly LineKind Shutdown = LineKind.Of(Reader, "shutdown", ShutdownLine());

    /// <summary>The decisive lines, as an add-on's voice carries them into ReShade.log.</summary>
    public static readonly DecisiveKinds Decisive = new(Reader);

    /// <summary>The kinds the reader declares, the add-ons' (<see cref="UpstreamLines"/>, <see cref="UpliftLines"/>) and the decisive ones included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        Started, AddOnRegistered, ProxyLoaded, D3d9Device, CreateSwapChain, Presenting, VulkanSwapchain, Exiting, ShaderFailed,
        HookFailed, Hooked, UntestedBuild, DesktopFocus, Voice, GotGoing, Stamped, Shutdown,
        .. UpstreamLines.Kinds, .. UpliftLines.Kinds, .. Decisive.All,
    ];

    /// <summary>The log beside the exe in <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<ReshadeEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.Read(Path.Join(gameFolder, FileName), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<ReshadeEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, ReshadeEvidence.Of);

    /// <summary>The last session of <paramref name="text"/>: from the last line that starts ReShade.</summary>
    public static string Session(string text) => LogSessions.Last(text, StartedLine());

    private static string Text(LogLine line, string group) => line.Group(group) ?? string.Empty;

    // evidence.py:1935: the file the line names, else the start of what it says.
    private static ShaderFailure Failure(LogLine line)
    {
        string what = Text(line, "target").Trim();
        Match file = FileWord().Match(what);
        return new ShaderFailure(line.Group("what") == "compile", file.Success ? file.Groups["file"].Value : what[..Math.Min(what.Length, 80)]);
    }

    [GeneratedRegex(@"Initializing crosire's ReShade", RegexOptions.CultureInvariant)]
    private static partial Regex StartedLine();

    [GeneratedRegex(@"Registered add-on ""(?<name>[^""]+)"" v(?<version>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnRegisteredLine();

    // ".*?" since a folder may hold an apostrophe.
    [GeneratedRegex(@"loaded from '(?<path>.*?\\d3d9\.dll)' into", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase)]
    private static partial Regex ProxyLoadedLine();

    [GeneratedRegex(@"Direct3DCreate9", RegexOptions.CultureInvariant)]
    private static partial Regex D3d9DeviceLine();

    [GeneratedRegex(@"CreateSwapChain", RegexOptions.CultureInvariant)]
    private static partial Regex CreateSwapChainLine();

    [GeneratedRegex(@"Presenting", RegexOptions.CultureInvariant)]
    private static partial Regex PresentingLine();

    [GeneratedRegex(@"vkCreateSwapchainKHR", RegexOptions.CultureInvariant)]
    private static partial Regex VulkanSwapchainLine();

    [GeneratedRegex(@"Exiting", RegexOptions.CultureInvariant)]
    private static partial Regex ExitingLine();

    [GeneratedRegex(@"Failed to (?<what>compile|load) (?<target>.{0,200})", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ShaderFailedLine();

    [GeneratedRegex(@"vtable::Hook\(Failed to find (?<entry>NVSDK_NGX_\w+_EvaluateFeature\w*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex HookFailedLine();

    [GeneratedRegex(@"vtable::Hook\(NVSDK_NGX_\w+_EvaluateFeature\w*\s*hooked", RegexOptions.CultureInvariant)]
    private static partial Regex HookedLine();

    [GeneratedRegex(@"untested build", RegexOptions.CultureInvariant)]
    private static partial Regex UntestedBuildLine();

    [GeneratedRegex(@"focus window is the desktop window", RegexOptions.CultureInvariant)]
    private static partial Regex DesktopFocusLine();

    // "| WARN  | [Name] ...".
    [GeneratedRegex(@"\|\s*(?<level>INFO|WARN|ERROR|DEBUG)\s*\|\s*\[(?<name>[^\]]+)\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex VoiceLine();

    [GeneratedRegex(@"registered add-on|redirecting|initialized runtime|swap ?chain|compiled|exiting|effect|created", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex GotGoingLine();

    [GeneratedRegex(@"^\d\d:\d\d:\d\d:\d{3} \[", RegexOptions.CultureInvariant)]
    private static partial Regex StampedLine();

    [GeneratedRegex(@"Unloading add-on|Exiting|Destroyed .* object|Uninstalling .* hook", RegexOptions.CultureInvariant)]
    private static partial Regex ShutdownLine();

    [GeneratedRegex(@"(?<file>[^\\/'""]+\.(?:fxh?|addon64|addon32|dll))\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FileWord();
}
