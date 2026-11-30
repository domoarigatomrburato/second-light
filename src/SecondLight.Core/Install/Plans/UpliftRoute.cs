using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The uplift route's own part (routes.md, the uplift row): GITC-Uplift's add-ons and helper beside the executable, its two
/// shaders, the runtime in a folder of its own, and somebody else's runtime beside the executable out of the way.
/// </summary>
internal static class UpliftRoute
{
    /// <summary>The folder its runtime goes into, below the install folder.</summary>
    public const string RuntimeFolder = "GITC-Uplift";

    // The shaders the add-on compiles, found by ReShade's search paths.
    private static readonly string[] _shaders = [ListedComponents.UpliftShader, ListedComponents.UpliftMaskShader];

    private const string ShaderFolder = "reshade-shaders/Shaders/";

    /// <summary>Adds the route's groups: <paramref name="addOns"/> (its purge set, beside the executable), the shaders, and the neighbour aside.</summary>
    public static void Add(PlanDraft draft, IEnumerable<PlanStep> addOns)
    {
        FolderSurvey survey = draft.Survey;
        draft.Group("PlanStepUplift", [.. addOns, .. _shaders.Select(name => draft.Place(survey.Beside(ShaderFolder + name), ComponentIds.Uplift, name))]);
        draft.Group("PlanStepUpliftNeighbour", Neighbour(draft));
        draft.Notes.Add(Texts.Text("PlanNoteUpliftSwitchedOff"));
    }

    /// <summary>The helper whose graphics preference is set besides the game's: it serves a game that is not 64-bit.</summary>
    public static IEnumerable<string> Helpers(PlanDraft draft) =>
        draft.Request.Facts.Bitness == Bitness.Bits64 ? [] : [draft.Survey.Beside(ListedComponents.UpliftHelper)];

    // install.md, "Moved-aside files": a nvngx_dlssnr.dll beside the executable that is not ours loads before the add-on's on
    // RTX 50; backed up and moved aside, said in a note. One of ours is held, since the plan no longer places it there.
    private static PlanStep[] Neighbour(PlanDraft draft)
    {
        string beside = draft.Survey.Beside(KnownFiles.NeuralRendering);
        if (draft.Survey.Foreign(beside))
        {
            draft.Notes.Add(Texts.Text("PlanNoteUpliftNeighbour"));
        }

        return [.. CleanUpSteps.Aside(draft.Survey, [beside])];
    }
}
