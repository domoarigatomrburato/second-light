using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The feeder's <c>dlss5-feed.cfg</c> (routes.md, "dlss5-feed.cfg"), which the add-on writes too: the file's keys kept, a comma
/// decimal put back with a full stop, the defaults it lacks after them, the person's choices over both, and the host's own
/// window.
/// </summary>
internal static class FeederCfg
{
    private const string Preset = "preset";
    private const string Hdr = "hdr";
    private const string WorkResolution = "work_resolution";
    private const string HostWindow = "host_window";

    // The defaults, in the add-on's order, each written only where the file lacks it: preset 0 is the DLL's own,
    // work_resolution 100 the whole frame.
    private static readonly (string Key, string Value)[] _defaults =
    [
        ("enabled", "1"), ("mode", "2"), (Hdr, "-1"), ("depth_inverted", "-1"), ("flags", "-1"), ("reset_every", "0"),
        ("warmup_rebuild", "180"), ("rebuild", "0"), ("log_frames", "3"), ("create_delay", "60"), (Preset, "0"),
        (WorkResolution, "100"), ("mv_scale_x", "1.0"), ("mv_scale_y", "1.0"),
    ];

    /// <summary>The file beside the executable.</summary>
    public static PlaceFile Of(PlanDraft draft)
    {
        string path = draft.Survey.Beside(PlanNames.FeederConfig);
        var config = KeyValueText.Parse(draft.Survey.Content(path));
        FullStops(config);
        foreach ((string key, string value) in _defaults)
        {
            _ = config.SetIfAbsent(key, value);
        }

        Choices(draft, config);
        Window(draft, config);
        return PlaceFile.Generated(path, EntryClass.Config, config.ToBytes());
    }

    // Issue #69: a game that calls setlocale made the add-on write its floats with a comma, which it then cannot read back;
    // only the comma changes, the digits stay.
    private static void FullStops(KeyValueText config)
    {
        foreach ((string key, string value) in config.Keys.Where(pair => KeyValueText.IsCommaDecimal(pair.Value)).ToList())
        {
            config.Set(key, value.Replace(',', '.'));
        }
    }

    // The person's choices. One put back to its default writes the default where the previous feeder install wrote a choice,
    // and keeps a hand edit otherwise; the model resolution counts only a feeder install's, since optiscaler reads it too.
    private static void Choices(PlanDraft draft, KeyValueText config)
    {
        RouteSettings read = draft.Read;
        RouteSettings? before = draft.Survey.PreviousChoices;
        Chosen(config, Preset, read.FeederPreset is { } preset ? (int)preset : null, before?.FeederPreset is not null);
        Chosen(config, Hdr, read.FeederHdr?.Number(), before?.FeederHdr is not null);
        Chosen(config, WorkResolution, read.ModelResolution, FeederBefore(draft) && before?.ModelResolution is not null);
    }

    private static void Chosen(KeyValueText config, string key, int? chosen, bool chosenBefore) =>
        _ = config.SetChosen(key, chosen, chosenBefore, Array.Find(_defaults, row => row.Key == key).Value);

    // The host's own window in the split layout; leaving it, back off where the previous feeder install split. Neither the spec
    // nor the reference names the add-on's default, so off is written: no host, no window.
    private static void Window(PlanDraft draft, KeyValueText config)
    {
        if (draft.Splits)
        {
            config.Set(HostWindow, "1");
        }
        else if (FeederBefore(draft) && draft.Survey.PreviousChoices is { } before && RouteComponents.SplitsFeeder(RouteId.Feeder, draft.Request.Facts, before))
        {
            config.Set(HostWindow, "0");
        }
    }

    private static bool FeederBefore(PlanDraft draft) => draft.Survey.PreviousComponents.ContainsKey(ComponentIds.Feeder);
}
