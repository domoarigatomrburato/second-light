using System.Collections.Frozen;
using System.Globalization;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// <c>dlss5-bridge.cfg</c> as the bridge route writes it (routes.md): written whole, stamped so every bridge version keeps
/// it, over the old file's keys, the route's contract, and the person's optical-flow choices, in that order of precedence.
/// </summary>
internal static class BridgeConfig
{
    /// <summary>
    /// The first line that keeps the file across bridge versions: from 1.4.0 the bridge replaces, with its defaults
    /// (<c>synth_after=0</c> among them), any file whose first line is neither its own version nor this (#127).
    /// </summary>
    public const string Stamp = "# dlss5-bridge keep";

    // Any stamp the bridge writes; one that is not Stamp says the bridge wrote the file itself.
    private const string StampPrefix = "# dlss5-bridge ";

    // The second line: file content the bridge skips as a comment, never translated.
    private const string Comment = "# written by Second Light; the line above keeps it across bridge versions";

    private const string Grid = "ofa_grid";
    private const string Perf = "ofa_perf";
    private const string Synth = "synth";
    private const string SynthAfter = "synth_after";
    private const string Source = "source";
    private const string SubstituteDelay = "3";

    // What a file the bridge wrote itself carries over, with the bridge's default for each: a person's choice in its panel
    // or by hand. The rest of such a file is that version's defaults, which the stamp would otherwise freeze.
    private static readonly FrozenDictionary<string, string> _carried = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Grid] = "2",
        [Perf] = "20",
        ["mv_sign_x"] = "0",
        ["mv_sign_y"] = "0",
        [Source] = "auto",
        [Synth] = "0",
        ["unwrap"] = "1",
        ["vk_sync"] = "0",
        ["vk_present"] = "0",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The file, and the notes for the report: the substitute contract when it is on, and the person's optical-flow choices.</summary>
    public static PlaceFile Of(PlanDraft draft)
    {
        string path = draft.Survey.Beside(PlanNames.BridgeConfig);
        KeyValueText config = Kept(draft.Survey.Content(path));
        Contract(draft, config);
        RouteSettings? before = draft.Survey.PreviousChoices;
        Chosen(draft, config, Grid, (draft.Read.OfaGrid?.Number(), before?.OfaGrid is not null), "PlanNoteBridgeOfaGrid" + draft.Read.OfaGrid);
        Chosen(draft, config, Perf, (draft.Read.OfaPerf?.Number(), before?.OfaPerf is not null), "PlanNoteBridgeOfaPerf" + draft.Read.OfaPerf);
        byte[] bytes = config.ToBytes(Stamp, Comment);
        return new(path, EntryClass.Config, FileFacts.Of(bytes), new GeneratedSource(bytes));
    }

    // The route's contract: the mirror on, and the substitute contract on only for a game without DLSS of its own (synth is
    // what allows it; synth_after is only its delay), said in a note.
    private static void Contract(PlanDraft draft, KeyValueText config)
    {
        bool ownDlss = draft.Request.Facts.Runtimes.OwnDlss;
        config.Set("vk_mirror", "1");
        config.Set(Synth, ownDlss ? "0" : "1");
        config.Set(SynthAfter, ownDlss ? "0" : SubstituteDelay);
        if (!ownDlss)
        {
            draft.Notes.Add(Texts.Format("PlanNoteBridgeSynth", SubstituteDelay));
        }
    }

    // The old file's keys that survive: every one under the keep stamp or no stamp; under the bridge's own stamp, only the
    // carried ones away from the bridge's defaults.
    private static KeyValueText Kept(ReadOnlyMemory<byte>? bytes)
    {
        var old = KeyValueText.Parse(bytes);
        if (old.FirstLine.StartsWith(StampPrefix, StringComparison.Ordinal) && old.FirstLine != Stamp)
        {
            old.Keep((key, value) => _carried.TryGetValue(key, out string? byDefault) && Differs(key, value, byDefault));
        }

        return old;
    }

    // A value away from the bridge's default: source as a word, any case; the rest as numbers, one that is no number taken
    // for the default.
    private static bool Differs(string key, string value, string byDefault) =>
        key == Source
            ? !string.Equals(value, byDefault, StringComparison.OrdinalIgnoreCase)
            : KeyValueText.Number(value) is { } number && number != KeyValueText.Number(byDefault);

    // The person's choice over everything, written as the bridge's number, with its note. Left at the bridge's default, the
    // bridge's default is written back where the previous install wrote a choice; else the file's value stays, a hand edit.
    private static void Chosen(PlanDraft draft, KeyValueText config, string key, (int? Number, bool Before) choice, string note)
    {
        if (choice.Number is { } chosen)
        {
            config.Set(key, chosen.ToString(CultureInfo.InvariantCulture));
            draft.Notes.Add(Texts.Text(note));
        }
        else if (choice.Before)
        {
            config.Set(key, _carried[key]);
        }
    }
}
