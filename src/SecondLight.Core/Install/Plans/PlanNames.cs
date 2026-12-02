using SecondLight.Core.Graphics;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>The file names the route plans know by heart: ReShade's proxy names and what a hand-installed OptiScaler brings.</summary>
internal static class PlanNames
{
    /// <summary>ReShade's settings file, beside the executable.</summary>
    public const string ReShadeIni = "ReShade.ini";

    /// <summary>The bridge's settings file, beside the executable.</summary>
    public const string BridgeConfig = "dlss5-bridge.cfg";

    /// <summary>ReShade's preset, beside the executable: the techniques it runs, in order.</summary>
    public const string ReShadePreset = "ReShadePreset.ini";

    /// <summary>The feeder's settings file, beside the executable.</summary>
    public const string FeederConfig = "dlss5-feed.cfg";

    /// <summary>The 64-bit ReShade's settings in the feeder's helper folder: add-ons only.</summary>
    public const string HelperReShadeIni = RecordNames.HelperFolder + "/" + ReShadeIni;

    /// <summary>Where ReShade finds shaders, below the executable's folder.</summary>
    public const string Shaders = "reshade-shaders/Shaders";

    /// <summary>Where ReShade finds textures, below the executable's folder.</summary>
    public const string Textures = "reshade-shaders/Textures";

    /// <summary>Every name ReShade loads as beside an executable: the five of "ReShade loads as", and Direct3D 9's.</summary>
    public static IReadOnlyList<string> ReShadeProxies { get; } = [.. Enum.GetValues<ReShadeProxy>().Select(proxy => proxy.FileName()), KnownFiles.D3d9];

    /// <summary>What a hand-installed OptiScaler brings beside its DLL: its settings and its forwarder.</summary>
    public static IReadOnlyList<string> OptiScalerCompanions { get; } = [KnownFiles.OptiScalerIni, KnownFiles.OptiScalerForwarder];

    /// <summary>The names OptiScaler loads as, in the order a blank choice tries them (routes.md, "The OptiScaler proxy name").</summary>
    public static IReadOnlyList<string> OptiScalerProxies { get; } = [.. Enum.GetValues<OptiScalerProxy>().Select(proxy => proxy.FileName())];

    /// <summary>What OptiScaler releases before 0.9 left beside the executable, which its own setup says conflict with a newer one.</summary>
    public static IReadOnlyList<string> OptiScalerLeftovers { get; } = ["nvapi64.dll", "nvngx.dll", "OptiScaler.asi", "Remove OptiScaler.bat", "Remove_OptiScaler.bat"];

    /// <summary>Every name the person's own frame generation files go in under, on any of their sets.</summary>
    public static IReadOnlyList<string> OwnFrameGenerationNames { get; } =
        [.. Enum.GetValues<OwnFrameGeneration>().SelectMany(files => files.FileNames()).Distinct(StringComparer.OrdinalIgnoreCase)];
}
