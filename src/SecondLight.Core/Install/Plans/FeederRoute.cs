using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The feeder route's own files (routes.md, the feeder row): its add-on for the game's architecture and mode, the host process
/// in the helper folder in the split layout, the shaders and the motion-vector provider's; its settings files are
/// <see cref="FeederConfigs"/>.
/// </summary>
internal static class FeederRoute
{
    /// <summary>The feeder's add-on for a game of <paramref name="facts"/> with <paramref name="read"/>: 32-bit, the helper's, or 64-bit.</summary>
    public static string AddOn(RouteFacts facts, RouteSettings read)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(read);
        return facts.Bitness != Bitness.Bits64 ? FeederRelease.Addon32
            : read.HelperProcess ? FeederRelease.HelperAddon
            : FeederRelease.Addon64;
    }

    /// <summary>The feeder release's files the game needs: its add-on, the host process in the split layout, the shader.</summary>
    public static IReadOnlyList<string> Files(RouteFacts facts, RouteSettings read) =>
        [AddOn(facts, read), .. RouteComponents.SplitsFeeder(RouteId.Feeder, facts, read) ? [FeederRelease.Host] : Array.Empty<string>(), FeederRelease.Shader];

    /// <summary>Adds the route's groups to <paramref name="draft"/>, and its notes.</summary>
    public static void Add(PlanDraft draft)
    {
        draft.Group("PlanStepFeeder", Feeder(draft));
        draft.Group("PlanStepFeederHost", Host(draft));
        draft.Group("PlanStepShaders", Shaders(draft));
        draft.Group("PlanStepFeederConfig", FeederConfigs.Of(draft));
        Notes(draft);
    }

    // The add-on, the other modes' add-ons out of ReShade's reach (placing one drops its move); renodx-dlss5 beside the
    // runtimes, and none of somebody else's left in the game's reach.
    private static IEnumerable<PlanStep> Feeder(PlanDraft draft)
    {
        string addOn = AddOn(draft.Request.Facts, draft.Read);
        return [.. Aside(draft.Survey, draft.Splits), draft.Place(draft.Survey.Beside(addOn), ComponentIds.Feeder, addOn), RoutePlans.Renodx(draft)];
    }

    // In the split layout, the host process and the 64-bit ReShade that loads its add-ons; nothing otherwise.
    private static IEnumerable<PlanStep> Host(PlanDraft draft) =>
        draft.Splits
            ? [draft.Place(draft.Runtime(FeederRelease.Host), ComponentIds.Feeder, FeederRelease.Host), draft.Place(draft.Runtime(KnownFiles.Dxgi), ComponentIds.ReShade, ReShadeInstaller.Runtime64)]
            : [];

    // Every feeder add-on not ours, and in the split layout a renodx-dlss5 beside the executable.
    private static IEnumerable<PlanStep> Aside(FolderSurvey survey, bool split) =>
        CleanUpSteps.Aside(survey, PlanNames.AddOnsOf(RouteId.Feeder).Concat(split ? [KnownFiles.RenodxAddon] : []).Select(survey.Beside));

    // The headers, the feed's shader, and only the provider the feed reads: LumeniteFX's eight other effects would all compile
    // at start-up (components.md).
    private static IEnumerable<PlanStep> Shaders(PlanDraft draft)
    {
        IEnumerable<PlanStep> provider = draft.Needs(ComponentIds.Lumenite) ? Lumenite(draft)
            : draft.Needs(ComponentIds.Vort) ? ShaderSteps.Vort(draft)
            : [];
        return [.. ShaderSteps.Headers(draft), draft.Place(ShaderSteps.Shader(draft, FeederRelease.Shader), ComponentIds.Feeder, FeederRelease.Shader), .. provider];
    }

    // LumeniteFX's kernel, its four includes and its texture, where its archive keeps them.
    private static IEnumerable<PlanStep> Lumenite(PlanDraft draft) =>
    [
        draft.Place(ShaderSteps.Shader(draft, Path.GetFileName(BranchSnapshots.LumeniteKernel)), ComponentIds.Lumenite, BranchSnapshots.LumeniteKernel),
        .. BranchSnapshots.LumeniteIncludes.Select(include => draft.Place(ShaderSteps.Shader(draft, "include/" + include), ComponentIds.Lumenite, include)),
        draft.Place(ShaderSteps.Texture(draft, Path.GetFileName(BranchSnapshots.LumeniteTexture)), ComponentIds.Lumenite, BranchSnapshots.LumeniteTexture),
    ];

    // routes.md: Smooth Motion off in the game; a provider whose shader the person installs is warned about, since a technique
    // list naming nothing shows only as a red error in the overlay; the built-in one and VORT on OpenGL are said.
    private static void Notes(PlanDraft draft)
    {
        draft.Notes.Add(Texts.Text("PlanNoteFeederSmoothMotion"));
        switch (FeederConfigs.Provider(draft))
        {
            case MotionProvider.Generic:
                draft.Warnings.Add(Texts.Text("PlanWarningFeederGeneric"));
                break;
            case MotionProvider.Launchpad:
                draft.Warnings.Add(Texts.Text("PlanWarningFeederLaunchpad"));
                break;
            case MotionProvider.BuiltIn:
                draft.Notes.Add(Texts.Text("PlanNoteFeederBuiltIn"));
                break;
            case MotionProvider.Vort when draft.Read.MotionProvider != MotionProvider.Vort:
                draft.Notes.Add(Texts.Text("PlanNoteFeederOpenGlVort"));
                break;
            default:
                break;
        }
    }
}
