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

/// <summary>Each family's file name, and the build list's family it is published as.</summary>
public static class RuntimeFamilies
{
    private static readonly (RuntimeFamily Family, string FileName, BuildFamily Build)[] _table =
    [
        (RuntimeFamily.SuperResolution, "nvngx_dlss.dll", BuildFamily.Dlss),
        (RuntimeFamily.FrameGeneration, "nvngx_dlssg.dll", BuildFamily.Dlssg),
        (RuntimeFamily.RayReconstruction, "nvngx_dlssd.dll", BuildFamily.Dlssd),
    ];

    /// <summary>The family's file name.</summary>
    public static string FileNameOf(RuntimeFamily family) => Array.Find(_table, row => row.Family == family).FileName;

    /// <summary>The family a file of this name belongs to, ignoring case; <see langword="null"/> for any other name.</summary>
    public static RuntimeFamily? Of(string fileName)
    {
        foreach ((RuntimeFamily family, string name, _) in _table)
        {
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase))
            {
                return family;
            }
        }

        return null;
    }

    /// <summary>The family NVIDIA's build list publishes as <paramref name="build"/>; <see langword="null"/> for a family that is not one of the three.</summary>
    internal static RuntimeFamily? Of(BuildFamily build)
    {
        foreach ((RuntimeFamily family, _, BuildFamily published) in _table)
        {
            if (published == build)
            {
                return family;
            }
        }

        return null;
    }
}
