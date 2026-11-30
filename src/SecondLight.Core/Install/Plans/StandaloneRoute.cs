using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The standalone route's own part (routes.md, the standalone row): kibblerz's add-on and its <c>nvngx.dll</c>, its shaders with
/// the headers and VORT, and <c>nvngx_dlssg.dll</c>. Its <c>ReShade.ini</c> gets the search paths and no preset: the add-on
/// schedules its two shaders itself.
/// </summary>
internal static class StandaloneRoute
{
    /// <summary>Adds the route's groups to <paramref name="draft"/>, and its notes.</summary>
    public static void Add(PlanDraft draft)
    {
        draft.Group("PlanStepStandalone", RoutePlans.AddOns(draft, ComponentIds.Standalone));
        draft.Group("PlanStepShaders", Shaders(draft));
        draft.Group("PlanStepDlssg", FrameGeneration(draft));
        draft.Notes.AddRange([Texts.Text("PlanNoteStandalone"), Texts.Text("PlanNoteStandaloneBridge")]);
    }

    // The headers, the feed's shader, the boundary shader unless the gathered release lacks it, and VORT.
    private static IEnumerable<PlanStep> Shaders(PlanDraft draft)
    {
        IEnumerable<string> own = draft.Files.Holds(ComponentIds.Standalone, StandaloneComponent.StandaloneBoundary) != false
            ? [StandaloneComponent.StandaloneShader, StandaloneComponent.StandaloneBoundary]
            : [StandaloneComponent.StandaloneShader];
        return [.. ShaderSteps.Headers(draft), .. own.Select(name => draft.Place(ShaderSteps.Shader(draft, name), ComponentIds.Standalone, name)), .. ShaderSteps.Vort(draft)];
    }

    // nvngx_dlssg.dll beside the executable unless the game's own is kept there; below RTX 40 the add-on falls back to real
    // frames.
    private static IEnumerable<PlanStep> FrameGeneration(PlanDraft draft)
    {
        if (!draft.Needs(ComponentIds.Dlssg))
        {
            draft.Skipped.Add(Texts.Text("PlanSkippedDlssgKept"));
            return [];
        }

        if (draft.Request.Facts.Gpu?.Card?.Sm is < CardNames.Rtx40)
        {
            draft.Notes.Add(Texts.Text("PlanNoteStandaloneRealFrames"));
        }

        string path = draft.Survey.Beside(KnownFiles.FrameGeneration);
        return draft.Files.Failure(ComponentIds.Dlssg) is { } why
            ? Unfetched(draft, path, why)
            : [draft.Place(path, ComponentIds.Dlssg, KnownFiles.FrameGeneration)];
    }

    // A download that failed: frame generation is optional to the add-on, and one the previous install placed stays.
    private static IEnumerable<PlanStep> Unfetched(PlanDraft draft, string path, string why)
    {
        if (!draft.Survey.Previous.Contains(path) || draft.Survey.PreviousComponents.GetValueOrDefault(ComponentIds.Dlssg) is not { } label)
        {
            draft.Notes.Add(Texts.Format("PlanNoteDlssgFailed", why));
            return [];
        }

        draft.Notes.Add(Texts.Format("PlanNoteDlssgFailedKept", why));
        draft.Components[ComponentIds.Dlssg] = label;
        return [new KeepEntry(path)];
    }
}
