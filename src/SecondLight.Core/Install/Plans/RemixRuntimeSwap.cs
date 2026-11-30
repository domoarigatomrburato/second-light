using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// remix.md, "Whose runtime is it", judged by the record's hashes, the runtime's two files decided together: ours is renewed
/// with the swap on, and stays ours with it off or when its download failed; the mod's runtime without the pass is swapped;
/// the mod's own with the pass is never replaced, and an update of the mod over ours takes the pair out of our ownership.
/// </summary>
internal static class RemixRuntimeSwap
{
    /// <summary>The runtime's group in <paramref name="draft"/> for the <c>.trex</c> at <paramref name="trex"/>: the flavour the runtime will have (null when unreadable), and whether it is swapped in now.</summary>
    public static (RemixFlavour? Flavour, bool Swapped) Add(PlanDraft draft, string trex)
    {
        string[] files = [.. ListedComponents.RemixRuntimeFiles.Select(name => FolderSurvey.Join(trex, name))];
        SurveyedFile? runtime = draft.Survey.At(FolderSurvey.Join(trex, KnownFiles.D3d9));
        string? failed = draft.Files.Failure(ComponentIds.RemixRuntime);
        bool swap = draft.Needs(ComponentIds.RemixRuntime);
        if (runtime is { Ours: true })
        {
            return swap && failed is null ? (Place(draft, files), true) : (Keep(draft, files, swap ? failed : null, runtime), false);
        }

        return swap && runtime?.Flavour == RemixFlavour.None ? Swapped(draft, files, failed) : (Mods(draft, files, swap, runtime), false);
    }

    /// <summary>Whether the swap is needed and cannot be made: the mod's runtime has no pass, is not ours, and its download failed.</summary>
    public static bool Failed(FolderSurvey survey, PlanFiles gathered, bool swap) =>
        swap && gathered.Failure(ComponentIds.RemixRuntime) is not null && survey.RemixFolder is { } trex
        && survey.At(FolderSurvey.Join(trex, KnownFiles.D3d9)) is { Ours: false, Flavour: RemixFlavour.None };

    // The mod's runtime without the pass, swapped with a warning; a failed download refuses the install after the gather
    // (GatheredRefusals), with nothing to switch on.
    private static (RemixFlavour? Flavour, bool Swapped) Swapped(PlanDraft draft, string[] files, string? failed)
    {
        if (failed is not null)
        {
            return (RemixFlavour.None, false);
        }

        draft.Warnings.Add(Texts.Text("PlanWarningRemixSwap"));
        return (Place(draft, files), true);
    }

    // The mod's runtime, which an update of the mod may have put over ours: the pair leaves our ownership together, left on disk.
    private static RemixFlavour? Mods(PlanDraft draft, string[] files, bool swap, SurveyedFile? runtime)
    {
        FolderSurvey survey = draft.Survey;
        draft.Group("PlanStepRemixRuntime", files.Where(path => survey.Previous.Contains(path) && !survey.MovedAside.Contains(path)).Select(path => new LeaveEntry(path)));
        if (swap && runtime is { Flavour: not null })
        {
            draft.Notes.Add(Texts.Text("PlanNoteRemixOwnRuntime"));
        }

        return runtime?.Flavour;
    }

    // The gathered runtime swapped in: its fork as the gather read it, lunks' neural one when it names neither (and for the
    // preview, which reads nothing).
    private static RemixFlavour Place(PlanDraft draft, string[] files)
    {
        draft.Group("PlanStepRemixRuntime", files.Select(path => draft.Place(path, ComponentIds.RemixRuntime, Path.GetFileName(path))));
        return draft.Files.SwappedFlavour == RemixFlavour.Uplift ? RemixFlavour.Uplift : RemixFlavour.Neural;
    }

    // The runtime we swapped in stays ours, at the version the previous install recorded, with a warning when its download
    // failed; its fork read again, lunks' neural one when it names neither (remix.md, "After a swap the flavour is read again").
    private static RemixFlavour Keep(PlanDraft draft, string[] files, string? failed, SurveyedFile runtime)
    {
        draft.Group("PlanStepRemixRuntime", files.Where(path => draft.Survey.At(path) is { Ours: true }).Select(path => new KeepEntry(path)));
        if (draft.Survey.PreviousComponents.GetValueOrDefault(ComponentIds.RemixRuntime) is { } label)
        {
            draft.Components[ComponentIds.RemixRuntime] = label;
        }

        if (failed is not null)
        {
            draft.Warnings.Add(Texts.Format("PlanWarningRuntimeFailedKept", KnownFiles.D3d9, failed));
        }

        return runtime.Flavour == RemixFlavour.Uplift ? RemixFlavour.Uplift : RemixFlavour.Neural;
    }
}
