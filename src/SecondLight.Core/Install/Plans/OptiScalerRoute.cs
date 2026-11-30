using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The optiscaler route (routes.md, the optiscaler row): no ReShade; the whole OptiScaler package, its DLL under the name the
/// game loads, <c>nvngx_dlssnr.dll</c> beside it, <c>nvngx_dlss.dll</c> for a game redirected from FSR or XeSS, the person's
/// own frame generation files, and <c>OptiScaler.ini</c>; what stands in its way taken out first.
/// </summary>
internal static class OptiScalerRoute
{
    // Left out of the package: debug symbols and import libraries, the setup scripts (they do by hand what the install does),
    // and the files the plan writes itself.
    private static readonly string[] _excluded =
        ["*.pdb", "*.exp", "*.lib", "setup_windows.bat", "setup_linux.sh", KnownFiles.OptiScalerIni, KnownFiles.NeuralRendering, KnownFiles.Dlss];

    /// <summary>Adds the route's groups to <paramref name="draft"/>, in their order, and its notes.</summary>
    public static void Add(PlanDraft draft)
    {
        string proxy = ProxyName(draft.Read, draft.Survey);
        draft.Notes.AddRange(
        [
            Texts.Format("PlanNoteOptiScalerProxy", proxy),
            Texts.Text(draft.Read.OverlayKey is null ? "PlanNoteOptiScalerSwitchOn" : "PlanNoteOptiScalerSwitchOnKey"),
            Texts.Text("PlanNoteOptiScalerNoUpdateCheck"),
        ]);
        draft.Group("PlanStepCleanUp", CleanUp(draft, proxy));
        draft.Group("PlanStepReframework", BaseSteps.Reframework(draft));
        draft.Group("PlanStepOptiScaler", [Package(draft.Survey, proxy)]);
        draft.Group("PlanStepDlssnr", [draft.Place(draft.Runtime(KnownFiles.NeuralRendering), ComponentIds.Dlssnr, KnownFiles.NeuralRendering)]);
        draft.Group("PlanStepDlss", BaseSteps.Dlss(draft));
        draft.Group("PlanStepOwnFrameGeneration", OwnFiles(draft));
        draft.Group("PlanStepOptiScalerIni", [OptiScalerIni.Of(draft)]);
    }

    /// <summary>
    /// The name OptiScaler loads as: the person's choice, else the first of its names that is free (nothing there, one of the
    /// previous install's files, or an OptiScaler already), skipping those the person's own frame generation files need; when
    /// none is free, the first of those not skipped, whose file the placing backs up.
    /// </summary>
    public static string ProxyName(RouteSettings read, FolderSurvey survey)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(survey);
        if (read.OptiScalerLoadsAs is { } chosen)
        {
            return chosen.FileName();
        }

        IReadOnlyList<string> needed = read.OwnFrameGeneration?.FileNames() ?? [];
        string[] open = [.. PlanNames.OptiScalerProxies.Where(name => !needed.Contains(name, StringComparer.OrdinalIgnoreCase))];
        return Array.Find(open, name => survey.At(survey.Beside(name)) is null or { Ours: true } || survey.HoldsOptiScaler(name)) ?? open[0];
    }

    // Another OptiScaler under another name (two copies fight), what releases before 0.9 left, and every other route's add-ons:
    // one not on the record is backed up and moved aside; one of ours is held, since the plan no longer places it.
    private static IEnumerable<PlanStep> CleanUp(PlanDraft draft, string proxy)
    {
        FolderSurvey survey = draft.Survey;
        string[] copies = [.. PlanNames.OptiScalerProxies.Where(name => !string.Equals(name, proxy, StringComparison.OrdinalIgnoreCase) && survey.HoldsOptiScaler(name))];
        string[] leftovers = [.. PlanNames.OptiScalerLeftovers.Where(name => survey.Foreign(survey.Beside(name)))];
        if (copies.Length > 0)
        {
            draft.Notes.Add(Texts.Format("PlanNoteOptiScalerCopies", string.Join(", ", copies)));
        }

        if (leftovers.Length > 0)
        {
            draft.Notes.Add(Texts.Format("PlanNoteOptiScalerLeftovers", string.Join(", ", leftovers)));
        }

        return CleanUpSteps.Aside(survey, copies.Concat(PlanNames.OptiScalerLeftovers).Concat(PlanNames.PurgedOn(draft.Request.Route)).Select(survey.Beside));
    }

    // The whole package beside the executable, its DLL under the proxy name.
    private static PlacePattern Package(FolderSurvey survey, string proxy) =>
        new(survey.Beside("*"), ComponentIds.OptiScaler, "")
        {
            Excluded = _excluded,
            Renamed = new Dictionary<string, string> { [KnownFiles.OptiScalerDll] = proxy },
        };

    // routes.md, "Own frame generation files": the tool's copy under the names the set needs, said experimental.
    private static IEnumerable<PlanStep> OwnFiles(PlanDraft draft)
    {
        if (draft.Read.OwnFrameGeneration is not { } files)
        {
            return [];
        }

        draft.Warnings.Add(Texts.Format("PlanWarningOwnFrameGeneration", files.Label()));
        draft.Notes.Add(Texts.Format(files == OwnFrameGeneration.Enabler ? "PlanNoteOwnFrameGenerationEnabler" : "PlanNoteOwnFrameGenerationSm86", files.Label()));
        return [.. files.FileNames().Select(name => draft.Place(draft.Survey.Beside(name), ComponentIds.OwnFrameGeneration, name))];
    }
}
