using SecondLight.Core.Executables;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What every ReShade route takes out of ReShade's way first (routes.md, "Every ReShade route", and "Route-switch purging").</summary>
internal static class CleanUpSteps
{
    /// <summary>
    /// Every other ReShade out of its reach, the other routes' add-ons, the older bridge add-on, and what a hand-installed
    /// OptiScaler under the proxy name brings. A file of ours is held by the transaction, since the plan no longer places it;
    /// one not on the record is backed up; one the previous install keeps aside stays aside.
    /// </summary>
    /// <param name="draft">The plan.</param>
    /// <param name="proxy">The name ReShade loads as; null for its layer.</param>
    public static IEnumerable<PlanStep> Of(PlanDraft draft, string? proxy)
    {
        FolderSurvey survey = draft.Survey;
        List<string> aside = [.. OtherReShades(survey, survey.InstallFolder), .. RouteAddOns.PurgedOn(draft.Request.Route).Select(survey.Beside)];
        if (proxy is not null && survey.HoldsOptiScaler(proxy))
        {
            draft.Notes.Add(Texts.Format("PlanNoteOptiScalerMoved", proxy));
            aside.AddRange(PlanNames.OptiScalerCompanions.Select(survey.Beside));
        }

        return Aside(survey, aside);
    }

    /// <summary>Each of <paramref name="paths"/> the plan moves aside (<see cref="FolderSurvey.KeptAside"/>), backed up, once: a name two lists hold moves once.</summary>
    internal static IEnumerable<PlanStep> Aside(FolderSurvey survey, IEnumerable<string> paths) =>
        paths.Distinct(StringComparer.OrdinalIgnoreCase).Where(survey.KeptAside).Select(path => new MoveAside(path, BackupKind.Backup));

    /// <summary>
    /// ReShade under any of its names in <paramref name="folder"/>, relative to the game folder, out of its reach: the folder an
    /// RTX Remix game starts in, below the executable's. A file of ours is held by the transaction; one not on the record is
    /// backed up; one the previous install keeps aside stays aside.
    /// </summary>
    public static IEnumerable<PlanStep> ReShadesIn(FolderSurvey survey, string folder) =>
        Aside(survey, OtherReShades(survey, folder));

    // ReShade under any of its names in folder, or a name a previous install kept aside: the one ReShade loads as, and DXVK's,
    // are placed over, which backs up what is there, so the plan drops their moves.
    private static IEnumerable<string> OtherReShades(FolderSurvey survey, string folder) =>
        PlanNames.ReShadeProxies.Select(name => FolderSurvey.Join(folder, name)).Where(path => survey.At(path) is null or { Content: ProxyContent.ReShade });
}
