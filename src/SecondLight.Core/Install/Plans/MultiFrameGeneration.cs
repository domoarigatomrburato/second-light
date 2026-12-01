using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// RTX 40 multi-frame generation on a ReShade route (routes.md, "Frame generation"): dashdogy's unlock, its two plugin files in
/// <c>plugins\</c> and its add-on beside the executable, read by a loader already there, or by Ultimate ASI Loader placed under
/// the first name the executable imports that nothing else holds. An opt-in extra: when it cannot go in, the install carries on
/// without it and says so. With the box off, an unlock an earlier install placed is not named, so the transaction takes it out.
/// </summary>
internal static class MultiFrameGeneration
{
    /// <summary>The folder beside the executable an ASI loader reads plugins from.</summary>
    public const string Plugins = "plugins";

    // The plugin the loader's settings name; it and the core DLL go into plugins, the add-on beside the executable.
    private const string Asi = "RTX40MFG.asi";
    private const string Section = "GlobalSets";

    // The loader's settings the unlock's own global.ini asks for, merged into the loader's <proxy>.ini.
    private static readonly (string Key, string Value)[] _loaderKeys =
    [
        ("LoadPlugins", "1"),
        ("LoadFromScriptsOnly", "1"),
        ("LoadExtraPlugins", Asi),
        ("DontLoadFromDllMain", "0"),
        ("ForceEntryPointHook", "0"),
    ];

    /// <summary>The names the loader can go in as, in the order tried: DirectInput's first, the author's example.</summary>
    public static IReadOnlyList<string> LoaderNames { get; } = [KnownFiles.Dinput8, KnownFiles.Version, KnownFiles.Winmm];

    /// <summary>The loader's settings file when it goes in as <paramref name="loader"/>: <c>dinput8.ini</c> beside <c>dinput8.dll</c>.</summary>
    public static string IniOf(string loader) => Path.ChangeExtension(loader, ".ini");

    /// <summary>
    /// Where the unlock can go in, from <paramref name="facts"/> (the loader names the executable imports, and an <c>.asi</c> of
    /// somebody else's in <c>plugins</c>), the names beside the executable holding a file of somebody else's
    /// (<paramref name="foreign"/>) or our own loader from the previous install (<paramref name="ours"/>), and whether REFramework
    /// takes <c>dinput8.dll</c> (<paramref name="reframework"/>). Only an imported name is ever loaded. A loader of somebody
    /// else's under one, reading <c>plugins</c>, is reused, unless ours is there; else ours goes under the first imported name
    /// nothing else holds. M7 derives <c>RouteFacts.LoaderNameFree</c> from <see cref="LoaderChoice.CanGoIn"/>.
    /// </summary>
    public static LoaderChoice LoaderName(LoaderFacts facts, IReadOnlySet<string> foreign, IReadOnlySet<string> ours, bool reframework)
    {
        ArgumentNullException.ThrowIfNull(facts);
        string[] imported = [.. Candidates(reframework).Where(facts.Imports.Contains)];
        string? reused = facts.Plugins && !imported.Any(ours.Contains) ? imported.FirstOrDefault(foreign.Contains) : null;
        return new(imported, reused, reused is null ? imported.FirstOrDefault(name => !foreign.Contains(name)) : null);
    }

    /// <summary>
    /// Adds the unlock's group to <paramref name="draft"/> when the box is on, with its notes; a warning instead when it cannot
    /// go in, and the previous install's unlock kept when a download it needs failed.
    /// </summary>
    public static void Add(PlanDraft draft)
    {
        if (!draft.Needs(ComponentIds.Mfg))
        {
            return;
        }

        FolderSurvey survey = draft.Survey;
        bool reframework = draft.Needs(ComponentIds.Reframework);
        LoaderChoice choice = LoaderName(survey.Loader, Held(survey, ours: false), Held(survey, ours: true), reframework);
        if ((draft.Files.Failure(ComponentIds.Mfg) ?? (choice.Free is null ? null : draft.Files.Failure(ComponentIds.AsiLoader))) is { } failed)
        {
            Unfetched(draft, failed, reframework);
        }
        else if (choice.Reused is { } reused)
        {
            draft.Notes.Add(Texts.Format("PlanNoteMfgLoaderPresent", reused, Plugins));
            Placed(draft, Unlock(draft));
        }
        else if (choice.Free is { } name)
        {
            Placed(draft, [.. Unlock(draft), draft.Place(survey.Beside(name), ComponentIds.AsiLoader, KnownFiles.Dinput8), .. Ini(draft, name)]);
        }
        else
        {
            Skip(draft, NoName(draft, choice.Imported, reframework));
        }
    }

    // The loader names beside the executable holding our own file from the previous install, or one of somebody else's.
    private static HashSet<string> Held(FolderSurvey survey, bool ours) =>
        [.. LoaderNames.Where(name => survey.At(survey.Beside(name)) is { } file && file.Ours == ours)];

    private static void Placed(PlanDraft draft, IEnumerable<PlanStep> steps)
    {
        draft.Group("PlanStepMfg", steps);
        draft.Notes.AddRange([Texts.Text("PlanNoteMfgTab"), Texts.Text("PlanNoteMfgResearch")]);
    }

    private static void Skip(PlanDraft draft, string why)
    {
        draft.Warnings.Add(Texts.Format("PlanWarningMfgSkipped", why));
        draft.Skipped.Add(Texts.Text("PlanSkippedMfg"));
    }

    // A download the unlock needs failed: what the previous install placed stays, at its versions, as a ray-reconstruction swap
    // does; with nothing placed before, the unlock is skipped.
    private static void Unfetched(PlanDraft draft, string why, bool reframework)
    {
        PlanStep[] kept = Kept(draft, reframework);
        if (kept.Length == 0)
        {
            Skip(draft, why);
            return;
        }

        draft.Group("PlanStepMfg", kept);
        draft.Warnings.Add(Texts.Format("PlanKeptAfterFailedDownload", Texts.Text("PlanMfgUnlock"), why));
    }

    // The previous install's unlock, loader and loader settings as entries kept; the person's loader settings set again, which
    // carries their edits.
    private static PlanStep[] Kept(PlanDraft draft, bool reframework)
    {
        FolderSurvey survey = draft.Survey;
        string[] loaders = [.. Candidates(reframework)];
        return
        [
            .. draft.KeepPrevious(ComponentIds.Mfg, ListedComponents.MfgFiles.Select(UnlockPath).Select(survey.Beside)),
            .. draft.KeepPrevious(ComponentIds.AsiLoader, loaders.SelectMany(name => new[] { name, IniOf(name) }).Select(survey.Beside)),
            .. PersonsLoaderKeys(survey, loaders),
        ];
    }

    // The loader keys set again in the person's own ini beside a loader the previous install placed.
    private static IEnumerable<PlanStep> PersonsLoaderKeys(FolderSurvey survey, string[] loaders) =>
        loaders.Where(name => survey.Previous.Contains(survey.Beside(name))).Select(name => survey.Beside(IniOf(name))).Where(survey.Foreign)
            .SelectMany(ini => _loaderKeys.Select(key => new SetConfigKey(ini, Section, key.Key, key.Value)));

    // The loader names this game leaves to the unlock: on an RE Engine game dinput8.dll is REFramework's.
    private static IEnumerable<string> Candidates(bool reframework) =>
        LoaderNames.Where(name => !(name == KnownFiles.Dinput8 && reframework));

    // Why no name is left: the executable imports none of them, or each it imports holds somebody else's file.
    private static string NoName(PlanDraft draft, IReadOnlyList<string> imported, bool reframework) =>
        imported.Count == 0
            ? Texts.Format("PlanWhyMfgNoImport", draft.Request.Facts.ExecutableName, string.Join(", ", Candidates(reframework)))
            : Texts.Format("PlanWhyMfgNamesTaken", string.Join(", ", imported));

    // The release's files, each where it goes.
    private static PlanStep[] Unlock(PlanDraft draft) =>
        [.. ListedComponents.MfgFiles.Select(name => draft.Place(draft.Survey.Beside(UnlockPath(name)), ComponentIds.Mfg, name))];

    // Where a file of the release goes, relative to the executable's folder: the add-on beside it, the others in plugins.
    private static string UnlockPath(string name) =>
        name.EndsWith(".addon64", StringComparison.OrdinalIgnoreCase) ? name : FolderSurvey.Join(Plugins, name);

    // The loader's <proxy>.ini: the person's own merged key by key, one of ours (or none) written whole, recorded as a config
    // file (install.md, the entries table).
    private static IEnumerable<PlanStep> Ini(PlanDraft draft, string loader) =>
        KeysOrOwnFile.At(draft.Survey, draft.Survey.Beside(IniOf(loader)), Section, _loaderKeys, EntryClass.Config);
}

/// <summary>Where the unlock goes in: beside a loader already there, or with ours under a free name.</summary>
/// <param name="Imported">The candidate names the executable imports, in the order tried.</param>
/// <param name="Reused">The imported name a loader of somebody else's that reads <c>plugins</c> sits under; null when none is reused.</param>
/// <param name="Free">The first imported name nothing but a file of ours holds, for our loader; null when a loader is reused or none is free.</param>
internal sealed record LoaderChoice(IReadOnlyList<string> Imported, string? Reused, string? Free)
{
    /// <summary>Whether the unlock can go in: a loader to reuse, or a free name for ours.</summary>
    public bool CanGoIn => Reused is not null || Free is not null;
}

/// <summary>What the survey reads for the multi-frame generation unlock's loader.</summary>
/// <param name="Imports">The names the loader can take that the executable imports; empty when it was not read.</param>
/// <param name="Plugins">The <c>plugins</c> folder beside the executable holds an <c>.asi</c> the previous install did not place: a loader reads it.</param>
internal sealed record LoaderFacts(IReadOnlySet<string> Imports, bool Plugins)
{
    /// <summary>Nothing read.</summary>
    public static LoaderFacts None { get; } = new(new HashSet<string>(), false);

    /// <summary>
    /// The facts of <paramref name="executable"/> (full) and of the <c>plugins</c> folder beside it; <see cref="None"/> when the
    /// executable is not given.
    /// </summary>
    /// <exception cref="IOException">An <c>.asi</c> listed as ours could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">An <c>.asi</c> listed as ours could not be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task<LoaderFacts> ReadAsync(string? executable, PriorInstall prior, CancellationToken cancellationToken) =>
        executable is null
            ? None
            : new(await ImportsAsync(executable, cancellationToken), await PluginsAsync(Path.Join(Path.GetDirectoryName(executable), MultiFrameGeneration.Plugins), prior, cancellationToken));

    // The loader names the executable imports; none when it cannot be read.
    private static async Task<IReadOnlySet<string>> ImportsAsync(string executable, CancellationToken cancellationToken) =>
        await FileBitness.ReadTablesAsync(executable, cancellationToken) is { } readable
            ? MultiFrameGeneration.LoaderNames.Where(readable.Imports.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : None.Imports;

    // routes.md, "Frame generation": an .asi in the plugins folder, not one the previous install placed, says a loader reads it.
    private static async Task<bool> PluginsAsync(string plugins, PriorInstall prior, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(plugins))
        {
            return false;
        }

        foreach (string asi in Directory.EnumerateFiles(plugins, "*.asi"))
        {
            if (!await prior.IsOursAsync(prior.At(asi), asi, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }
}
