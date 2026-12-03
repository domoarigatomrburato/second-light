using System.Globalization;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// <c>OptiScaler.ini</c> as the optiscaler route writes it (routes.md, "<c>OptiScaler.ini</c>"): only the keys of the table,
/// under their conditions, set in the file the folder holds, else in the one the package ships; every other key, comment and
/// section as it was; a key a setting gone back to blank no longer chooses is taken back by BridgeConfig's rule. OptiScaler
/// rewrites the file while it runs, so it is recorded as a config file, as <c>ReShade.ini</c> is.
/// </summary>
internal static class OptiScalerIni
{
    /// <summary>OptiScaler's own AMD FSR 3.1 frame-generation libraries, inside its package; without them the switch writes nothing.</summary>
    public static IReadOnlyList<string> FrameGenerationLibraries { get; } =
        ["OptiScaler/amd_fidelityfx_loader_dx12.dll", "OptiScaler/amd_fidelityfx_framegeneration_dx12.dll"];

    internal const string NeuralSection = "DlssNr";
    internal const string LogSection = "Log";
    internal const string Enabled = "Enabled";
    internal const string WorkingScale = "WorkingScale";
    internal const string LogToFile = "LogToFile";
    private const string UpscalerSection = "Upscalers";
    private const string InputSection = "Inputs";
    private const string True = "true";
    private const string False = "false";

    // OptiScaler's own word for "its default", which its shipped file uses for every key it leaves to itself.
    private const string Auto = "auto";

    // The FSR inputs OptiScaler hooks for a game shipping FSR 2/3 and no DLSS.
    private static readonly string[] _fsrInputs = ["EnableFsr2Inputs", "UseFsr2Inputs", "EnableFsr3Inputs", "UseFsr3Inputs", "EnableFfxInputs", "UseFfxInputs"];

    // The keys a setting chooses: the value it writes (null when the setting does not choose it), and the key's off value.
    // FSR 3.1 frame generation runs on the upscaler's output; wilsjo2's RTX 40 package has its unlock on.
    private static readonly (string Section, string Key, Func<RouteSettings, string?> Chosen, string Off)[] _chosenKeys =
    [
        (NeuralSection, WorkingScale, read => read.ModelResolution is { } percent ? (percent / 100.0).ToString("0.0#", CultureInfo.InvariantCulture) : null, Auto),
        (NeuralSection, "Preset", read => read.OptiScalerPreset is { } preset ? Number((int)preset) : null, "0"),
        (NeuralSection, "Style", read => read.OptiScalerStyle is { } style ? Number((int)style) : null, "0"),
        ("Menu", "ShortcutKey", read => read.OverlayKey is { } key ? string.Create(CultureInfo.InvariantCulture, $"0x{key:X2}") : null, Auto),
        ("FrameGen", "Enabled", read => When(read.FrameGeneration, True), False),
        ("FrameGen", "FGInput", read => When(read.FrameGeneration, "upscaler"), Auto),
        ("FrameGen", "FGOutput", read => When(read.FrameGeneration, "fsrfg"), Auto),
        ("OptiFG", "HUDFix", read => When(read.FrameGeneration, True), False),
        ("DLSSG", "AdaMfgUnlock", read => When(IsMfg(read), True), False),
    ];

    /// <summary>The file, and what the plan says of it: frame generation left out for a package without its libraries, with the RTX 40 unlock warned of when both are on.</summary>
    public static PlaceFile Of(PlanDraft draft)
    {
        string path = draft.Survey.Beside(KnownFiles.OptiScalerIni);
        ReadOnlyMemory<byte>? shipped = Shipped(draft.Files);
        var ini = IniText.Parse(draft.Survey.Content(path) ?? shipped);
        Neural(ini, draft.Read);
        Log(ini);
        _ = ini.Set("Hotfix", "CheckForUpdate", "false");
        Upscalers(ini, draft.Request.Facts);
        Chosen(draft, ini, IniText.Parse(shipped));
        return PlaceFile.Generated(path, EntryClass.Config, ini.ToBytes());
    }

    // The file the package ships, once gathered: a new file keeps its comments and defaults.
    private static ReadOnlyMemory<byte>? Shipped(PlanFiles files) =>
        files.Holds(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni) == true ? files.Content(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni) : null;

    // Neural rendering on, and on a build that runs before super resolution its passes ("auto" is 1 there, so 3 passes kept
    // from an earlier install do not stay) and its placement unless the person set it.
    private static void Neural(IniText ini, RouteSettings read)
    {
        _ = ini.Set(NeuralSection, Enabled, True);
        if (read.OptiScaler.RunsBeforeSuperResolution)
        {
            _ = ini.Set(NeuralSection, "Passes", read.OptiScalerPasses switch { NeuralPasses.Two => "2", NeuralPasses.Three => "3", _ => "1" });
            _ = ini.SetIfAbsent(NeuralSection, "RunBeforeSR", True);
        }
    }

    // The log the diagnosis reads: on when it is not, at level 2 only where the build left it on auto or said nothing.
    private static void Log(IniText ini)
    {
        if (!string.Equals(ini.Value(LogSection, LogToFile), True, StringComparison.OrdinalIgnoreCase))
        {
            _ = ini.Set(LogSection, LogToFile, True);
        }

        string? level = ini.Value(LogSection, "LogLevel");
        if (string.IsNullOrEmpty(level) || string.Equals(level, "auto", StringComparison.OrdinalIgnoreCase))
        {
            _ = ini.Set(LogSection, "LogLevel", "2");
        }
    }

    // Direct3D 11: FSR 2.2 on Direct3D 12 carries the model, which refuses Direct3D 11. A game with FSR or XeSS and no DLSS:
    // its calls as OptiScaler's input, and DLSS the upscaler on Direct3D 12.
    private static void Upscalers(IniText ini, RouteFacts facts)
    {
        bool dx11 = facts.Api == GraphicsApi.DX11;
        if (dx11)
        {
            _ = ini.Set(UpscalerSection, "Dx11Upscaler", "fsr22_12");
        }

        if (facts.Runtimes.OwnDlss || facts.Runtimes.Upscaler == Upscaler.None)
        {
            return;
        }

        if (facts.Api == GraphicsApi.DX12)
        {
            _ = ini.Set(UpscalerSection, "Dx12Upscaler", "dlss");
        }

        string[] inputs = facts.Runtimes.Upscaler == Upscaler.Xess ? ["EnableXeSSInputs"] : [.. _fsrInputs, .. dx11 ? ["UseFsr2Dx11Inputs"] : Array.Empty<string>()];
        foreach (string input in inputs)
        {
            _ = ini.Set(InputSection, input, True);
        }
    }

    // Each key of the table the settings choose set to its value; one they no longer choose and the previous OptiScaler install
    // wrote goes back to the package's value, else to its off value; one we never wrote stays as the person left it.
    private static void Chosen(PlanDraft draft, IniText ini, IniText package)
    {
        RouteSettings now = draft.Read with { FrameGeneration = draft.Read.FrameGeneration && CarriesFrameGeneration(draft) };
        RouteSettings? before = Written(draft.Survey);
        foreach ((string section, string key, Func<RouteSettings, string?> chosen, string off) in _chosenKeys)
        {
            if (chosen(now) is { } value)
            {
                _ = ini.Set(section, key, value);
            }
            else if (before is not null && chosen(before) is not null)
            {
                _ = ini.Set(section, key, package.Value(section, key) ?? off);
            }
        }

        if (now.FrameGeneration && IsMfg(now))
        {
            draft.Warnings.Add(Texts.Text("PlanWarningOptiScalerMfgFrameGeneration"));
        }
    }

    // What the previous OptiScaler install wrote, as the settings that chose it: frame generation's keys only when it placed the
    // package's libraries, which its record lists; null after another route's install, or none.
    private static RouteSettings? Written(FolderSurvey survey) =>
        survey.PreviousReplay is { Route: RouteId.OptiScaler, Choices: var choices }
            ? choices with { FrameGeneration = choices.FrameGeneration && FrameGenerationLibraries.All(library => survey.Previous.Contains(survey.Beside(library))) }
            : null;

    // Whether the package carries FSR 3.1 frame generation's libraries (not known in the preview, which shows the keys); a note
    // says when it does not, and nothing is written.
    private static bool CarriesFrameGeneration(PlanDraft draft)
    {
        if (FrameGenerationLibraries.Any(library => draft.Files.Holds(ComponentIds.OptiScaler, library) == false))
        {
            draft.Notes.Add(Texts.Text("PlanNoteOptiScalerNoFrameGeneration"));
            return false;
        }

        return true;
    }

    private static bool IsMfg(RouteSettings read) => read.OptiScaler == OptiScalerBuild.Wilsjo2Mfg;

    private static string? When(bool chosen, string value) => chosen ? value : null;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
