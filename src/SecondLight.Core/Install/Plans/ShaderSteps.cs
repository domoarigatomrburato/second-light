using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;

namespace SecondLight.Core.Install.Plans;

/// <summary>The shaders the feeder and the standalone add-on need below <c>reshade-shaders</c>: ReShade's headers and VORT's motion vectors.</summary>
internal static class ShaderSteps
{
    /// <summary>ReShade's three shader headers, which the routes' shaders include.</summary>
    public static IEnumerable<PlanStep> Headers(PlanDraft draft) =>
        BranchSnapshots.Headers.Select(header => draft.Place(Shader(draft, header), ComponentIds.ShaderHeaders, header));

    /// <summary>
    /// VORT's <c>vort_Motion.fx</c>, its includes under <c>Shaders/Includes</c> (only the download names them: a pattern) and its
    /// texture, each at its place in the archive.
    /// </summary>
    public static IEnumerable<PlanStep> Vort(PlanDraft draft) =>
    [
        draft.Place(Shader(draft, Path.GetFileName(BranchSnapshots.VortMotion)), ComponentIds.Vort, BranchSnapshots.VortMotion),
        new PlacePattern(Shader(draft, "Includes/*.fxh"), ComponentIds.Vort, BranchSnapshots.VortIncludes),
        draft.Place(Texture(draft, Path.GetFileName(BranchSnapshots.VortTexture)), ComponentIds.Vort, BranchSnapshots.VortTexture),
    ];

    /// <summary>The path of the shader file <paramref name="name"/> (a path below the shaders folder when it holds <c>/</c>).</summary>
    public static string Shader(PlanDraft draft, string name) => draft.Survey.Beside(FolderSurvey.Join(PlanNames.Shaders, name));

    /// <summary>The path of the texture <paramref name="name"/>.</summary>
    public static string Texture(PlanDraft draft, string name) => draft.Survey.Beside(FolderSurvey.Join(PlanNames.Textures, name));
}
