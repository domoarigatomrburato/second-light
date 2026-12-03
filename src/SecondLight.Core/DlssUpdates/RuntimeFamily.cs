using SecondLight.Core.Components.Mirror;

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

/// <summary>Each family's file name, the build list's family it is published as, and its label.</summary>
public static class RuntimeFamilies
{
    private static readonly (RuntimeFamily Family, BuildFamily Build, string LabelKey)[] _table =
    [
        (RuntimeFamily.SuperResolution, BuildFamily.Dlss, "DlssLabelSuperResolution"),
        (RuntimeFamily.FrameGeneration, BuildFamily.Dlssg, "DlssLabelFrameGeneration"),
        (RuntimeFamily.RayReconstruction, BuildFamily.Dlssd, "DlssLabelRayReconstruction"),
    ];

    private static readonly RuntimeFamily[] _all = [.. _table.Select(row => row.Family)];

    /// <summary>The three families, in their order.</summary>
    public static IReadOnlyList<RuntimeFamily> All => _all;

    /// <summary><paramref name="families"/>, or every family when none is named.</summary>
    public static IReadOnlyCollection<RuntimeFamily> OrAll(IReadOnlyCollection<RuntimeFamily> families)
    {
        ArgumentNullException.ThrowIfNull(families);
        return families.Count == 0 ? All : families;
    }

    public static string FileNameOf(RuntimeFamily family) => MirrorFamilies.NameOf(Row(family).Build);

    /// <summary>The family a file of this name belongs to, ignoring case; <see langword="null"/> for any other name.</summary>
    public static RuntimeFamily? Of(string fileName)
    {
        int at = Array.FindIndex(_all, family => string.Equals(FileNameOf(family), fileName, StringComparison.OrdinalIgnoreCase));
        return at < 0 ? null : _all[at];
    }

    /// <summary>The family NVIDIA's build list publishes as <paramref name="build"/>; <see langword="null"/> for a family that is not one of the three.</summary>
    internal static RuntimeFamily? Of(BuildFamily build)
    {
        int at = Array.FindIndex(_table, row => row.Build == build);
        return at < 0 ? null : _table[at].Family;
    }

    /// <summary>The resource key of the family's label.</summary>
    internal static string LabelKeyOf(RuntimeFamily family) => Row(family).LabelKey;

    private static (RuntimeFamily Family, BuildFamily Build, string LabelKey) Row(RuntimeFamily family)
    {
        int at = Array.FindIndex(_table, row => row.Family == family);
        return at >= 0 ? _table[at] : throw new ArgumentOutOfRangeException(nameof(family), family, "not a DLSS runtime family");
    }
}
