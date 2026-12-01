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

    /// <summary>The renderer in <paramref name="folder"/>, one of <see cref="Folders"/>, relative to the executable.</summary>
    public static string RendererIn(string folder) => FolderSurvey.Join(folder, Renderer);
}
