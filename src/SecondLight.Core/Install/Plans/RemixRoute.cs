using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The remix route (remix.md, "The remix route: what install does"): every ReShade out of the game, <c>nvngx_dlssnr.dll</c>
/// into the mod's <c>.trex</c>, the runtime swapped when the person asks and the ownership table allows, and one line in
/// <c>rtx.conf</c> switching the runtime's neural pass on. Nothing else is written; no ReShade, feeder or add-on goes in.
/// </summary>
internal static class RemixRoute
{
    // The runtime's settings file.
    private const string Config = "rtx.conf";

    private const string On = "True";

    // The folder holding the .trex at remix (relative to the game folder): the one the game starts in.
    private static string ParentOf(string remix) => remix.LastIndexOf('/', StringComparison.Ordinal) is var last and >= 0 ? remix[..last] : "";

    // The folder the game starts in when it is not the executable's (install), whose own clean-up covers it; null without a
    // .trex.
    private static string? StartFolder(string? remix, string install) =>
        remix is not null && ParentOf(remix) is var parent && !string.Equals(parent, install, StringComparison.OrdinalIgnoreCase) ? parent : null;

    /// <summary>
    /// The survey's rows for the <c>.trex</c> at <paramref name="remix"/> (null: none), relative to the game folder: the runtime,
    /// whose fork is read, and the files the route places beside it; ReShade under any name in the folder the game starts in;
    /// and the <c>rtx.conf</c> files. A row the executable's folder already has is read once, by the survey.
    /// </summary>
    public static IEnumerable<(string Path, SurveyReads Reads)> SurveyRows(string? remix)
    {
        if (remix is null)
        {
            return [];
        }

        return
        [
            (FolderSurvey.Join(remix, KnownFiles.D3d9), SurveyReads.RemixFlavour),
            (FolderSurvey.Join(remix, KnownFiles.RemixNgx), SurveyReads.None),
            (FolderSurvey.Join(remix, KnownFiles.NeuralRendering), SurveyReads.None),
            .. PlanNames.ReShadeProxies.Select(name => (FolderSurvey.Join(ParentOf(remix), name), SurveyReads.Proxy)),
            .. Configs(remix).Select(path => (path, SurveyReads.None)),
        ];
    }

    // The rtx.conf files the route may edit, in the order tried: beside the .trex at remix, then in the game folder.
    private static IEnumerable<string> Configs(string remix) =>
        new[] { FolderSurvey.Join(ParentOf(remix), Config), Config }.Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds the route's groups to <paramref name="draft"/>; without a runtime only the clean-up, which phase 1 refuses anyway.</summary>
    /// <exception cref="InvalidOperationException">The facts name a Remix runtime the survey was not asked to read: a wiring error.</exception>
    public static void Add(PlanDraft draft)
    {
        FolderSurvey survey = draft.Survey;
        if (draft.Request.Facts.Runtimes.RemixRuntime is not null && survey.RemixFolder is null)
        {
            throw new InvalidOperationException("the facts name a Remix runtime the folder survey did not read");
        }

        IEnumerable<PlanStep> started = StartFolder(survey.RemixFolder, survey.InstallFolder) is { } start ? CleanUpSteps.ReShadesIn(survey, start) : [];
        draft.Group("PlanStepCleanUp", [.. CleanUpSteps.Of(draft, null), .. started]);
        if (survey.RemixFolder is not { } trex)
        {
            return;
        }

        (RemixFlavour? flavour, bool swapped) = RemixRuntimeSwap.Add(draft, trex);
        draft.Group("PlanStepDlssnr", [draft.Place(FolderSurvey.Join(trex, KnownFiles.NeuralRendering), ComponentIds.Dlssnr, KnownFiles.NeuralRendering)]);
        if (flavour is { } known && RemixNeuralPass.EnableKey(known) is { } key)
        {
            draft.Group("PlanStepRtxConf", Line(draft, trex, key));
        }

        draft.Notes.AddRange([Texts.Text("PlanNoteRemixMenu"), Texts.Text("PlanNoteRemixAfterDlss"), Texts.Text(swapped ? "PlanNoteRemixExperimental" : "PlanNoteRemixBeta")]);
    }

    // The one line: in the rtx.conf beside the .trex, else the game folder's; with neither, a file of ours where the game starts,
    // written as the line would be added to an empty file. One of ours is written again.
    private static IEnumerable<PlanStep> Line(PlanDraft draft, string trex, string key)
    {
        string path = Configs(trex).FirstOrDefault(config => draft.Survey.At(config) is not null) ?? Configs(trex).First();
        var generated = IniText.ParseOwned(ReadOnlyMemory<byte>.Empty);
        _ = generated.SetOwned(path, null, key, On);
        return KeysOrOwnFile.At(draft.Survey, path, null, [(key, On)], generated.ToBytes());
    }
}
