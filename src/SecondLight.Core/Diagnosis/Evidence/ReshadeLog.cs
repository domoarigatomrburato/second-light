using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// ReShade's own log, <c>ReShade.log</c> beside the exe (diagnosis.md, "Every log and file the tool reads"): its tail, cut to the
/// last session, read as the kinds below. The neural-upstream add-on (<c>[NRPRE]</c>) and GITC-Uplift write their runs here too.
/// </summary>
internal static partial class ReshadeLog
{
    public const string Reader = "reshade";

    /// <summary>The log's file name, beside the exe.</summary>
    public const string FileName = "ReShade.log";

    /// <summary>How much of the log's end is read.</summary>
    public const int Cap = 250_000;

    public static readonly LineKind Started = Kind("started", StartedLine());
    public static readonly LineKind AddOnRegistered = Kind("addon-registered", AddOnRegisteredLine());
    public static readonly LineKind ProxyLoaded = Kind("proxy-loaded", ProxyLoadedLine());
    public static readonly LineKind D3d9Device = Kind("d3d9-device", D3d9DeviceLine());
    public static readonly LineKind CreateSwapChain = Kind("create-swapchain", CreateSwapChainLine());
    public static readonly LineKind Presenting = Kind("presenting", PresentingLine());
    public static readonly LineKind VulkanSwapchain = Kind("vulkan-swapchain", VulkanSwapchainLine());
    public static readonly LineKind Exiting = Kind("exiting", ExitingLine());
    public static readonly LineKind ShaderFailed = Kind("shader-failed", ShaderFailedLine());
    public static readonly LineKind HookFailed = Kind("hook-failed", HookFailedLine());
    public static readonly LineKind Hooked = Kind("hooked", HookedLine());
    public static readonly LineKind UntestedBuild = Kind("untested-build", UntestedBuildLine());
    public static readonly LineKind DesktopFocus = Kind("desktop-focus", DesktopFocusLine());
    public static readonly LineKind Voice = Kind("voice", VoiceLine());
    public static readonly LineKind GotGoing = Kind("got-going", GotGoingLine());
    public static readonly LineKind Stamped = Kind("stamped", StampedLine());
    public static readonly LineKind Shutdown = Kind("shutdown", ShutdownLine());

    /// <summary>The kinds the reader declares, the decisive ones (<see cref="DecisiveLines"/>) and the add-ons' (<see cref="UpstreamEvidence"/>, <see cref="UpliftEvidence"/>) included.</summary>
    public static IReadOnlyList<LineKind> Kinds { get; } =
    [
        Started, AddOnRegistered, ProxyLoaded, D3d9Device, CreateSwapChain, Presenting, VulkanSwapchain, Exiting, ShaderFailed,
        HookFailed, Hooked, UntestedBuild, DesktopFocus, Voice, GotGoing, Stamped, Shutdown,
        .. UpstreamEvidence.Kinds, .. UpliftEvidence.Kinds, .. DecisiveLines.For(Reader),
    ];

    /// <summary>The log beside the exe in <paramref name="gameFolder"/>, dated against <paramref name="installed"/>.</summary>
    public static LogReading<ReshadeEvidence> Read(string gameFolder, DateTimeOffset? installed) =>
        Read(LogText.Read(Path.Join(gameFolder, FileName), Cap), installed);

    /// <summary><paramref name="log"/> as this reader reads it.</summary>
    public static LogReading<ReshadeEvidence> Read(LogText log, DateTimeOffset? installed) => LogReading.Of(log, installed, ReshadeEvidence.Of);

    /// <summary>The last session of <paramref name="text"/>: from the last line that starts ReShade.</summary>
    public static string Session(string text) => LogSessions.Last(text, StartedLine());

    private static LineKind Kind(string name, Regex pattern) => new($"{Reader}.{name}", Reader, pattern);

    // model.py:306: ReShade's first line.
    [GeneratedRegex(@"Initializing crosire's ReShade", RegexOptions.CultureInvariant)]
    private static partial Regex StartedLine();

    // chain.py:1075: which add-ons loaded, with their versions.
    [GeneratedRegex(@"Registered add-on ""(?<name>[^""]+)"" v(?<version>\S+)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex AddOnRegisteredLine();

    // chain.py:1283: ReShade's own d3d9.dll loaded, as a proxy, from this path; ".*?" since a folder may hold an apostrophe.
    [GeneratedRegex(@"loaded from '(?<path>.*?\\d3d9\.dll)' into", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase)]
    private static partial Regex ProxyLoadedLine();

    // chain.py:1064: the app made a Direct3D 9 device.
    [GeneratedRegex(@"Direct3DCreate9", RegexOptions.CultureInvariant)]
    private static partial Regex D3d9DeviceLine();

    // chain.py:1064 and 1371: a DXGI swap chain.
    [GeneratedRegex(@"CreateSwapChain", RegexOptions.CultureInvariant)]
    private static partial Regex CreateSwapChainLine();

    // chain.py:1372.
    [GeneratedRegex(@"Presenting", RegexOptions.CultureInvariant)]
    private static partial Regex PresentingLine();

    // chain.py:1373: a Vulkan swap chain.
    [GeneratedRegex(@"vkCreateSwapchainKHR", RegexOptions.CultureInvariant)]
    private static partial Regex VulkanSwapchainLine();

    // chain.py:1370.
    [GeneratedRegex(@"Exiting", RegexOptions.CultureInvariant)]
    private static partial Regex ExitingLine();

    // evidence.py:1934: "Failed to compile|load <file>".
    [GeneratedRegex(@"Failed to (?<what>compile|load) (?<target>.{0,200})", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ShaderFailedLine();

    // chain.py:2073.
    [GeneratedRegex(@"vtable::Hook\(Failed to find (?<entry>NVSDK_NGX_\w+_EvaluateFeature\w*)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex HookFailedLine();

    // chain.py:2078.
    [GeneratedRegex(@"vtable::Hook\(NVSDK_NGX_\w+_EvaluateFeature\w*\s*hooked", RegexOptions.CultureInvariant)]
    private static partial Regex HookedLine();

    // chain.py:1469.
    [GeneratedRegex(@"untested build", RegexOptions.CultureInvariant)]
    private static partial Regex UntestedBuildLine();

    // chain.py:1475.
    [GeneratedRegex(@"focus window is the desktop window", RegexOptions.CultureInvariant)]
    private static partial Regex DesktopFocusLine();

    // chain.py:576 and 1392: an add-on speaking under its name, "| WARN  | [Name] ...".
    [GeneratedRegex(@"\|\s*(?<level>INFO|WARN|ERROR|DEBUG)\s*\|\s*\[(?<name>[^\]]+)\]", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex VoiceLine();

    // model.py:664: a word that says ReShade got further than starting.
    [GeneratedRegex(@"registered add-on|redirecting|initialized runtime|swap ?chain|compiled|exiting|effect|created", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex GotGoingLine();

    // A line with ReShade's own stamp, "hh:mm:ss:mmm [pid]": the session's first and last.
    [GeneratedRegex(@"^\d\d:\d\d:\d\d:\d{3} \[", RegexOptions.CultureInvariant)]
    private static partial Regex StampedLine();

    // routes.py:1106: ReShade shutting down in order.
    [GeneratedRegex(@"Unloading add-on|Exiting|Destroyed .* object|Uninstalling .* hook", RegexOptions.CultureInvariant)]
    private static partial Regex ShutdownLine();
}
