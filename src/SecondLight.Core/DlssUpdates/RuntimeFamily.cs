using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Graphics;

namespace SecondLight.Core.DlssUpdates;

/// <summary>NVIDIA's three DLSS runtimes a game ships and the update keeps current, in the order they are listed.</summary>
public enum RuntimeFamily
{
    /// <summary><c>nvngx_dlss.dll</c>.</summary>
    SuperResolution,

    /// <summary><c>nvngx_dlssg.dll</c>.</summary>
    FrameGeneration,

    /// <summary><c>nvngx_dlssd.dll</c>.</summary>
    RayReconstruction,
}

/// <summary>Each family's file name, and the build list's family it is published as.</summary>
public static class RuntimeFamilies
{
    private static readonly RuntimeFamily[] _all = Enum.GetValues<RuntimeFamily>();

    /// <summary>The three families, in their order.</summary>
    public static IReadOnlyList<RuntimeFamily> All => _all;

    /// <summary><paramref name="families"/>, or every family when none is named.</summary>
    public static IReadOnlyCollection<RuntimeFamily> OrAll(IReadOnlyCollection<RuntimeFamily> families)
    {
        ArgumentNullException.ThrowIfNull(families);
        return families.Count == 0 ? All : families;
    }

    /// <summary>The family's file name.</summary>
    public static string FileNameOf(RuntimeFamily family) => family switch
    {
        RuntimeFamily.SuperResolution => KnownFiles.Dlss,
        RuntimeFamily.FrameGeneration => KnownFiles.FrameGeneration,
        _ => KnownFiles.RayReconstruction,
    };

    /// <summary>The family a file of this name belongs to, ignoring case; <see langword="null"/> for any other name.</summary>
    public static RuntimeFamily? Of(string fileName)
    {
        int at = Array.FindIndex(_all, family => string.Equals(FileNameOf(family), fileName, StringComparison.OrdinalIgnoreCase));
        return at < 0 ? null : _all[at];
    }

    /// <summary>The family NVIDIA's build list publishes as <paramref name="build"/>; <see langword="null"/> for a family that is not one of the three.</summary>
    internal static RuntimeFamily? Of(BuildFamily build) => build switch
    {
        BuildFamily.Dlss => RuntimeFamily.SuperResolution,
        BuildFamily.Dlssg => RuntimeFamily.FrameGeneration,
        BuildFamily.Dlssd => RuntimeFamily.RayReconstruction,
        _ => null,
    };
}
