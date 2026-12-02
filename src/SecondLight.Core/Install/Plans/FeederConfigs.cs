using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The feeder's settings files (routes.md, the feeder row): its keys in <c>ReShade.ini</c>, the preset with the provider's
/// technique above the feed's, <c>dlss5-feed.cfg</c> (<see cref="FeederCfg"/>), and the host's add-ons-only <c>ReShade.ini</c>.
/// </summary>
internal static class FeederConfigs
{
    private const string FeedTechnique = "DLSS5_Feed@DLSS5_Feed.fx";
    private const string ProviderDefinition = "DLSS5_MV_PROVIDER";

    // The preset's technique lists: the order ReShade runs them in, and the order its overlay shows them.
    private static readonly string[] _techniqueLists = ["Techniques", "TechniqueSorting"];

    // The provider shaders the route installs (RouteComponents picks the one a game needs), each with the technique the feed
    // reads it through.
    private static readonly (string Component, string Technique)[] _techniques =
    [
        (ComponentIds.Lumenite, "Lumenite_Kernel@lumenite_Kernel.fx"),
        (ComponentIds.Vort, "vort_MotionEffects@vort_Motion.fx"),
    ];

    /// <summary>
    /// The feeder's keys in <c>ReShade.ini</c>: ours as the preset when the one it names is not the feed's to edit, the search
    /// paths, the provider the feed reads (other definitions kept), and the person's keys and overlay settings from another
    /// install, only those this file lacks.
    /// </summary>
    public static Action<IniText> Ini(PlanDraft draft) => ini =>
    {
        OursOverElsewhere(draft, ini);
        ReShadeIni.SearchPaths(ini);
        ReShadeIni.Define(ini, Definition(draft));
        CarryOver(draft, ini);
    };

    /// <summary>The preset, <c>dlss5-feed.cfg</c>, and in the split layout the host's <c>ReShade.ini</c>.</summary>
    public static IEnumerable<PlanStep> Of(PlanDraft draft)
    {
        yield return PresetFile(draft);
        yield return FeederCfg.Of(draft);
        if (draft.Splits)
        {
            yield return ReShadeIni.AddOnsOnly(draft, draft.Runtime(PlanNames.ReShadeIni));
        }
    }

    // The preset (the person's when ReShade.ini names one the feed may edit, ReShadePreset.ini otherwise): the provider's
    // technique, then the feed's, first in each list the preset has (Techniques always), the person's after them; the provider
    // defined where the feed reads it, its own section too when the feed's menu wrote one. A provider technique the previous
    // feeder install placed and this one does not is taken out: its shader goes.
    private static PlaceFile PresetFile(PlanDraft draft)
    {
        string path = PersonsPreset(draft) ?? draft.Survey.Beside(PlanNames.ReShadePreset);
        var preset = IniText.Parse(draft.Survey.Content(path));
        string[] ours = [.. _techniques.Where(row => draft.Needs(row.Component)).Select(row => row.Technique), FeedTechnique];
        string[] gone = [.. _techniques.Where(row => Stale(draft, row.Component)).Select(row => row.Technique)];
        foreach (string list in _techniqueLists)
        {
            string? techniques = preset.Value(null, list);
            if (techniques is not null || list == _techniqueLists[0])
            {
                _ = preset.Set(null, list, ReShadeIni.Join([.. ours, .. ReShadeIni.Split(techniques).Where(technique => !ours.Contains(technique) && !gone.Contains(technique))]));
            }
        }

        string definition = Definition(draft);
        ReShadeIni.Define(preset, null, definition);
        if (ReShadeIni.Defines(preset, FeederRelease.Shader))
        {
            ReShadeIni.Define(preset, FeederRelease.Shader, definition);
        }

        return PlaceFile.Generated(path, EntryClass.Config, preset.ToBytes());
    }

    // A provider's shader the previous feeder install placed and this one does not.
    private static bool Stale(PlanDraft draft, string component) =>
        draft.Survey.PreviousReplay?.Route == RouteId.Feeder && draft.Survey.PreviousComponents.ContainsKey(component) && !draft.Needs(component);

    // The preset ReShade.ini names below the install folder, which the feed is written in so ReShade runs it; null when it names
    // none there, or names another file the plan writes.
    private static string? PersonsPreset(PlanDraft draft) =>
        draft.Survey.NamedPreset is { } named && !new[] { PlanNames.ReShadeIni, PlanNames.FeederConfig }.Any(name => string.Equals(named, draft.Survey.Beside(name), StringComparison.OrdinalIgnoreCase))
            ? named
            : null;

    // A preset ReShade.ini names outside the install folder gives way to ours, said: the feed would not run from ours otherwise,
    // and the tool writes nothing outside the game's folder.
    private static void OursOverElsewhere(PlanDraft draft, IniText ini)
    {
        if (ReShadeIni.NamedPreset(ini) is { } named && PersonsPreset(draft) is null)
        {
            ReShadeIni.NameOurPreset(ini);
            draft.Notes.Add(Texts.Format("PlanNoteFeederPresetElsewhere", named));
        }
    }

    // The person's keys and overlay settings from the newest other install that has them, only those this file lacks.
    private static void CarryOver(PlanDraft draft, IniText ini)
    {
        if (draft.Survey.OtherReShade is not { } other)
        {
            return;
        }

        bool copied = false;
        foreach ((string section, string key, string value) in other.Keys)
        {
            copied |= ini.SetIfAbsent(section, key, value);
        }

        if (copied)
        {
            draft.Notes.Add(Texts.Format("PlanNoteFeederCarried", other.Folder));
        }
    }

    /// <summary>The provider the feed reads on this game.</summary>
    public static MotionProvider Provider(PlanDraft draft) => RouteComponents.ProviderFor(draft.Request.Facts.Api, draft.Read.MotionProvider);

    private static string Definition(PlanDraft draft) => FormattableString.Invariant($"{ProviderDefinition}={(int)Provider(draft)}");
}
