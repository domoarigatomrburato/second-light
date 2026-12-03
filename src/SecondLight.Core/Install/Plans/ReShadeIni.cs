using System.Text;
using SecondLight.Core.Archives;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary><c>ReShade.ini</c> as every ReShade route writes it: the keys the spec lists set in the person's own file.</summary>
internal static class ReShadeIni
{
    internal const string AddonSection = "ADDON";
    internal const string AddonSwitchSection = "RenoDX.DLSS5";
    internal const string NeuralUplift = "NeuralUplift";

    // ReShade writes it once its overlay has been opened.
    internal const string OverlayCollapsed = "OverlayCollapsed";
    private const string InputSection = "INPUT";
    private const string GeneralSection = "GENERAL";
    private const string Definitions = "PreprocessorDefinitions";
    private const string PresetPath = "PresetPath";
    private const string OurPreset = @".\" + PlanNames.ReShadePreset;

    /// <summary>The sections that hold what the person set up in the overlay: key bindings, its behaviour, its theme.</summary>
    public static IReadOnlyList<string> CarriedSections { get; } = [InputSection, "OVERLAY", "STYLE"];

    /// <summary>
    /// routes.md: add-on loading; <c>renodx-dlss5</c>'s own switch where it loads (<see cref="LoadingAddOns"/>); the route's own
    /// keys, which <paramref name="own"/> sets; the overlay key; every other line as the person left it.
    /// </summary>
    public static PlaceFile Of(PlanDraft draft, Action<IniText>? own)
    {
        string path = draft.Survey.Beside(PlanNames.ReShadeIni);
        IniText ini = LoadingAddOns(draft, path);
        own?.Invoke(ini);
        if (draft.Read.OverlayKey is { } key)
        {
            _ = ini.Set(InputSection, "KeyOverlay", FormattableString.Invariant($"{key},0,0,0"));
        }

        return PlaceFile.Generated(path, EntryClass.Config, ini.ToBytes());
    }

    /// <summary>
    /// The <c>ReShade.ini</c> at <paramref name="path"/> of a ReShade that loads add-ons and runs no shader (the feeder's host):
    /// add-on loading and <c>renodx-dlss5</c>'s switch where it loads (<see cref="LoadingAddOns"/>), every other line kept.
    /// </summary>
    public static PlaceFile AddOnsOnly(PlanDraft draft, string path)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return PlaceFile.Generated(path, EntryClass.Config, LoadingAddOns(draft, path).ToBytes());
    }

    // The ReShade.ini at path as the survey read it, with add-on loading set: ReShade loads the add-ons beside it. On the routes
    // that load renodx-dlss5 besides renodx, the ReShade.ini of the folder it loads in (beside the runtimes) gets its own switch,
    // only when absent: a deliberate off survives.
    private static IniText LoadingAddOns(PlanDraft draft, string path)
    {
        IniText ini = IniText.Parse(draft.Survey.Content(path)).Set(AddonSection, "AddonPath", @".\");
        if (RouteComponents.PlacesKrishRenodx(draft.Request.Route) && path == draft.Runtime(PlanNames.ReShadeIni))
        {
            _ = ini.SetIfAbsent(AddonSwitchSection, NeuralUplift, "1");
        }

        return ini;
    }

    /// <summary>
    /// Where ReShade finds the shaders and textures a route places, each added after the person's own search paths when the
    /// list lacks it, and its preset only when none is named (routes.md: the feeder, standalone and uplift).
    /// </summary>
    public static void SearchPaths(IniText ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        Searching(ini, "EffectSearchPaths", @".\reshade-shaders\Shaders\**");
        Searching(ini, "TextureSearchPaths", @".\reshade-shaders\Textures\**");
        _ = ini.SetIfAbsent(GeneralSection, PresetPath, OurPreset);
    }

    // The search path list key with path in it, after the person's entries; left as it is when it holds path already.
    private static void Searching(IniText ini, string key, string path)
    {
        string[] paths = [.. Split(ini.Value(GeneralSection, key))];
        if (!paths.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            _ = ini.Set(GeneralSection, key, Join([.. paths, path]));
        }
    }

    /// <summary>The preset <paramref name="ini"/> names (<c>PresetPath</c>) as written; null when it names none.</summary>
    public static string? NamedPreset(IniText ini) => ini?.Value(GeneralSection, PresetPath) is { Length: > 0 } named ? named : null;

    /// <summary>The preset the <c>ReShade.ini</c> whose bytes are <paramref name="ini"/> names, as <see cref="NamedPreset(IniText)"/> reads it.</summary>
    public static string? NamedPreset(ReadOnlyMemory<byte> ini) => NamedPreset(IniText.Parse(ini));

    /// <summary>Names <c>ReShadePreset.ini</c> beside the executable as ReShade's preset.</summary>
    public static void NameOurPreset(IniText ini) => _ = ini?.Set(GeneralSection, PresetPath, OurPreset);

    /// <summary>
    /// The preset path <paramref name="named"/> as ReShade reads it from beside the executable, relative to
    /// <paramref name="installFolder"/> (full), <c>/</c> separated; null when it lies outside that folder or is no file path.
    /// </summary>
    public static string? PresetBelow(string? named, string installFolder)
    {
        if (named is null)
        {
            return null;
        }

        if (Path.IsPathFullyQualified(named))
        {
            return RecordPaths.KeyBelow(installFolder, named);
        }

        try
        {
            return SafePath.Parts(named) is { Length: > 0 } parts ? string.Join('/', parts) : null;
        }
        catch (UnsafePathException)
        {
            return null; // Climbs out of the folder, or is absolute in Windows' spelling on another host.
        }
    }

    /// <summary>ReShade's global preprocessor definitions with <paramref name="definition"/> (<c>NAME=value</c>) in, replacing one of the same name.</summary>
    public static void Define(IniText ini, string definition) => Define(ini, GeneralSection, definition);

    /// <summary>The preprocessor definitions of <paramref name="section"/> (null: a preset's own) with <paramref name="definition"/> in, replacing one of the same name.</summary>
    public static void Define(IniText ini, string? section, string definition)
    {
        ArgumentNullException.ThrowIfNull(ini);
        string name = NameOf(definition);
        _ = ini.Set(section, Definitions, Join([.. Split(ini.Value(section, Definitions)).Where(item => NameOf(item) != name), definition]));
    }

    /// <summary>Whether <paramref name="section"/> sets preprocessor definitions of its own.</summary>
    public static bool Defines(IniText ini, string section) => ini.Value(section, Definitions) is not null;

    /// <summary>
    /// A ReShade list read: items between single commas, <c>,,</c> standing for a comma inside one, empty items dropped; none for
    /// null.
    /// </summary>
    public static IEnumerable<string> Split(string? list)
    {
        if (list is null)
        {
            yield break;
        }

        StringBuilder item = new();
        for (int at = 0; at < list.Length; at++)
        {
            if (list[at] != ',')
            {
                _ = item.Append(list[at]);
            }
            else if (at + 1 < list.Length && list[at + 1] == ',')
            {
                _ = item.Append(',');
                at++;
            }
            else
            {
                if (item.Length > 0)
                {
                    yield return item.ToString();
                }

                _ = item.Clear();
            }
        }

        if (item.Length > 0)
        {
            yield return item.ToString();
        }
    }

    /// <summary>A ReShade list written: items between commas, a comma inside one doubled.</summary>
    public static string Join(IEnumerable<string> items) => string.Join(",", items.Select(item => item.Replace(",", ",,", StringComparison.Ordinal)));

    private static string NameOf(string definition) => definition.Split('=', 2)[0].Trim();
}
