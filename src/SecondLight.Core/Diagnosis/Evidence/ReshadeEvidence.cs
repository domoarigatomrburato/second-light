using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>An add-on ReShade registered: <c>Registered add-on "&lt;name&gt;" v&lt;version&gt;</c>.</summary>
internal sealed record AddOn(string Name, string Version, LogLine Line);

/// <summary>An add-on speaking in ReShade.log under its name: <c>| WARN  | [&lt;name&gt;] ...</c>; one that speaks is loaded.</summary>
/// <param name="Name">The name in brackets.</param>
/// <param name="Level">INFO, WARN, ERROR or DEBUG.</param>
/// <param name="Line">The line.</param>
internal sealed record Voice(string Name, string Level, LogLine Line);

/// <summary>A file ReShade failed to compile or load.</summary>
/// <param name="Compile">It failed to compile, else to load.</param>
/// <param name="File">The file's name (<c>DLSS5_Feed.fx</c>), or the start of what the line names when it names no file.</param>
/// <param name="Line">The line.</param>
internal sealed record ShaderFailure(bool Compile, string File, LogLine Line);

/// <summary>
/// What ReShade's last session says (diagnosis.md, "Every log and file the tool reads", the ReShade log's row), each list in the
/// order of the log.
/// </summary>
/// <param name="Blank">The session holds nothing but white space: a file with nothing in it is not a log.</param>
/// <param name="Lines">Every line the session holds of the reader's kinds, in order: what the report keeps.</param>
/// <param name="Started">ReShade's first line, <c>Initializing crosire's ReShade</c>: the session is whole.</param>
/// <param name="AddOns">The add-ons registered.</param>
/// <param name="ProxyLoaded">The paths of a ReShade proxy named <c>d3d9.dll</c> loaded into the game, as written (Windows paths).</param>
/// <param name="D3d9Device">The app made a Direct3D 9 device (<c>Direct3DCreate9</c>).</param>
/// <param name="CreateSwapChain">A DXGI swap chain was made (<c>CreateSwapChain</c>).</param>
/// <param name="Presenting">ReShade presented (<c>Presenting</c>).</param>
/// <param name="VulkanSwapchain">A Vulkan swap chain was made (<c>vkCreateSwapchainKHR</c>).</param>
/// <param name="Exiting">ReShade's <c>Exiting</c>.</param>
/// <param name="ShaderFailures">Every <c>Failed to compile|load</c>, essential or not: the diagnosis sorts them by the route's shaders.</param>
/// <param name="HookFailed">Each <c>vtable::Hook(Failed to find NVSDK_NGX_*_EvaluateFeature*</c>, as the entry point.</param>
/// <param name="Hooked">Each <c>vtable::Hook(NVSDK_NGX_*_EvaluateFeature* ... hooked</c>.</param>
/// <param name="UntestedBuild">An add-on said it runs an <c>untested build</c>.</param>
/// <param name="DesktopFocus">ReShade's <c>focus window is the desktop window</c>.</param>
/// <param name="Voices">Every line an add-on wrote under its name.</param>
/// <param name="GotGoing">Lines that say ReShade got further than starting (an add-on, a redirect, a runtime, a swap chain, a compile...).</param>
/// <param name="FirstStamp">The session's first line stamped with ReShade's clock, for the session's length; null with none.</param>
/// <param name="LastStamp">The session's last stamped line.</param>
/// <param name="Upstream">What neural-upstream wrote under <c>[NRPRE]</c>.</param>
/// <param name="Uplift">What GITC-Uplift wrote.</param>
/// <param name="Decisive">The decisive lines that reached ReShade.log through an add-on's voice.</param>
internal sealed partial record ReshadeEvidence(
    bool Blank,
    IReadOnlyList<LogLine> Lines,
    IReadOnlyList<LogLine> Started,
    IReadOnlyList<AddOn> AddOns,
    IReadOnlyList<Fact<string>> ProxyLoaded,
    IReadOnlyList<LogLine> D3d9Device,
    IReadOnlyList<LogLine> CreateSwapChain,
    IReadOnlyList<LogLine> Presenting,
    IReadOnlyList<LogLine> VulkanSwapchain,
    IReadOnlyList<LogLine> Exiting,
    IReadOnlyList<ShaderFailure> ShaderFailures,
    IReadOnlyList<Fact<string>> HookFailed,
    IReadOnlyList<LogLine> Hooked,
    IReadOnlyList<LogLine> UntestedBuild,
    IReadOnlyList<LogLine> DesktopFocus,
    IReadOnlyList<Voice> Voices,
    IReadOnlyList<LogLine> GotGoing,
    LogLine? FirstStamp,
    LogLine? LastStamp,
    UpstreamEvidence Upstream,
    UpliftEvidence Uplift,
    DecisiveEvidence Decisive)
{
    /// <summary>The name ReShade registers the bridge add-on under; its registration ties the bridge's log to this session.</summary>
    public const string BridgeAddOn = "DLSS 5 Bridge";

    /// <summary>The clock of the session's last registration of the bridge add-on, or null when it has none stamped.</summary>
    public TimeSpan? BridgeRegistered => AddOns.LastOrDefault(addOn => addOn.Name.StartsWith(BridgeAddOn, StringComparison.Ordinal))?.Line.Clock;

    /// <summary>The evidence in <paramref name="text"/>, the log's tail: its last session read as <see cref="ReshadeLog.Kinds"/>.</summary>
    public static ReshadeEvidence Of(string text)
    {
        string session = ReshadeLog.Session(text);
        LogLine[] lines = [.. LogLines.Of(session, ReshadeLog.Kinds)];
        LogLine[] stamped = [.. Of(lines, ReshadeLog.Stamped)];
        return new ReshadeEvidence(
            string.IsNullOrWhiteSpace(session),
            lines,
            Of(lines, ReshadeLog.Started),
            [.. Of(lines, ReshadeLog.AddOnRegistered).Select(line => new AddOn(line.Match.Groups["name"].Value, line.Match.Groups["version"].Value, line))],
            Group(lines, ReshadeLog.ProxyLoaded, "path"),
            Of(lines, ReshadeLog.D3d9Device),
            Of(lines, ReshadeLog.CreateSwapChain),
            Of(lines, ReshadeLog.Presenting),
            Of(lines, ReshadeLog.VulkanSwapchain),
            Of(lines, ReshadeLog.Exiting),
            [.. Of(lines, ReshadeLog.ShaderFailed).Select(Failure)],
            Group(lines, ReshadeLog.HookFailed, "entry"),
            Of(lines, ReshadeLog.Hooked),
            Of(lines, ReshadeLog.UntestedBuild),
            Of(lines, ReshadeLog.DesktopFocus),
            [.. Of(lines, ReshadeLog.Voice).Select(line => new Voice(line.Match.Groups["name"].Value.Trim(), line.Match.Groups["level"].Value, line))],
            Of(lines, ReshadeLog.GotGoing),
            stamped.FirstOrDefault(),
            stamped.LastOrDefault(),
            UpstreamEvidence.Of(lines),
            UpliftEvidence.Of(lines),
            DecisiveEvidence.Of(lines));
    }

    private static LogLine[] Of(LogLine[] lines, LineKind kind) => [.. lines.Where(line => line.Kind == kind)];

    private static Fact<string>[] Group(LogLine[] lines, LineKind kind, string group) =>
        [.. Of(lines, kind).Select(line => new Fact<string>(line.Match.Groups[group].Value, line))];

    // evidence.py:1935: the file the line names, else the start of what it says.
    private static ShaderFailure Failure(LogLine line)
    {
        Match match = line.Match;
        string what = match.Groups["target"].Value.Trim();
        Match file = FileWord().Match(what);
        return new ShaderFailure(match.Groups["what"].Value == "compile", file.Success ? file.Groups["file"].Value : what[..Math.Min(what.Length, 80)], line);
    }

    [GeneratedRegex(@"(?<file>[^\\/'""]+\.(?:fxh?|addon64|addon32|dll))\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FileWord();
}
