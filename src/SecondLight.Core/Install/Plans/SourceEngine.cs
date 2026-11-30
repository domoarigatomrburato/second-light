using SecondLight.Core.Executables;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// A Source engine game's Direct3D 9 renderer, which loads <c>d3d9.dll</c> from its own folder with an altered search path,
/// never from beside the executable: DXVK's <c>d3d9.dll</c> goes beside it (#224).
/// </summary>
internal static class SourceEngine
{
    /// <summary>The renderer's file name.</summary>
    public const string Renderer = "shaderapidx9.dll";

    /// <summary>Where the renderer sits, relative to the executable: the 64-bit build's <c>bin/win64</c> (the 2024 update) first, then <c>bin</c>.</summary>
    public static IReadOnlyList<string> Folders { get; } = ["bin/win64", "bin"];

    /// <summary>
    /// The architecture of each renderer, by its folder relative to the executable's; one whose architecture cannot be read is
    /// left out. <paramref name="full"/> gives the full path of a path relative to the executable's folder.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyDictionary<string, Bitness>> RenderersAsync(Func<string, string> full, CancellationToken cancellationToken)
    {
        Dictionary<string, Bitness> renderers = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (string folder in Folders)
        {
            string path = full(folder + "/" + Renderer);
            if (File.Exists(path) && await PeImage.BitnessOfAsync(path, cancellationToken) is { } bitness)
            {
                renderers[folder] = bitness;
            }
        }

        return renderers;
    }
}
