using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// DXVK beside the game (routes.md, "Translation layers and Vulkan"): Direct3D 11, 9 or 8 translated to Vulkan, so ReShade
/// reaches the game as its Vulkan layer. Anything already under DXVK's names that is not ours is backed up by the
/// placing, whatever it is.
/// </summary>
internal static class DxvkSteps
{
    /// <summary>The paths DXVK takes on <paramref name="draft"/>'s game, relative to the game folder; none when the game does not go through it.</summary>
    public static IReadOnlyList<string> Paths(PlanDraft draft)
    {
        RouteFacts facts = draft.Request.Facts;
        if (!RouteComponents.UsesDxvk(draft.Request.Route, facts, draft.Read.Dxvk))
        {
            return [];
        }

        string? folder = SourceFolder(draft.Survey, facts);
        return [.. Names(facts.Api).Select(name => draft.Survey.Beside(folder is null ? name : folder + "/" + name))];
    }

    /// <summary>DXVK's files for the game's API, from the archive's folder for its architecture; the borderless-window note.</summary>
    public static IEnumerable<PlanStep> Of(PlanDraft draft)
    {
        IReadOnlyList<string> paths = Paths(draft);
        if (paths.Count == 0)
        {
            return [];
        }

        draft.Notes.Add(Texts.Text("PlanNoteDxvkBorderless"));
        Bitness bitness = draft.Request.Facts.Bitness ?? Bitness.Bits64;
        return [.. paths.Select(path => draft.Place(path, ComponentIds.Dxvk, ReleaseComponents.DxvkFile(bitness, Path.GetFileName(path))))];
    }

    // Direct3D 8 is a front end on DXVK's own d3d9.dll, so both go in; any other API through DXVK is a Direct3D 11 game
    // (a known executable keeps DXVK whatever API was set by hand: the detected one decides).
    private static string[] Names(GraphicsApi api) => api switch
    {
        GraphicsApi.DX9 => [KnownFiles.D3d9],
        GraphicsApi.DX8 => [KnownFiles.D3d8, KnownFiles.D3d9],
        _ => [KnownFiles.Dxgi, KnownFiles.D3d11],
    };

    // A Source engine Direct3D 9 game's renderer folder, relative to the executable's, whose renderer matches the game's
    // architecture; a 32-bit game looks in bin only. Null for any other game: DXVK goes beside the executable.
    private static string? SourceFolder(FolderSurvey survey, RouteFacts facts)
    {
        if (facts.Api != GraphicsApi.DX9 || facts.Bitness is not { } bitness)
        {
            return null;
        }

        IEnumerable<string> folders = bitness == Bitness.Bits64 ? SourceEngine.Folders : SourceEngine.Folders.Skip(1);
        return folders.FirstOrDefault(folder => survey.SourceRenderers.TryGetValue(folder, out Bitness found) && found == bitness);
    }
}
