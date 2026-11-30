using System.Globalization;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// <c>OptiScaler.ini</c> as the optiscaler route writes it (routes.md, "<c>OptiScaler.ini</c>"): only the keys of the table,
/// under their conditions, set in the file the folder holds, else in the one the package ships; every other key, comment and
/// section as it was. OptiScaler rewrites the file while it runs, so it is recorded as a config file, as <c>ReShade.ini</c> is.
/// </summary>
internal static class OptiScalerIni
{
    /// <summary>OptiScaler's own AMD FSR 3.1 frame-generation libraries, inside its package; without them the switch writes nothing.</summary>
    public static IReadOnlyList<string> FrameGenerationLibraries { get; } =
        ["OptiScaler/amd_fidelityfx_loader_dx12.dll", "OptiScaler/amd_fidelityfx_framegeneration_dx12.dll"];

    private const string NeuralSection = "DlssNr";
    private const string LogSection = "Log";
    private const string UpscalerSection = "Upscalers";
    private const string InputSection = "Inputs";
    private const string True = "true";

    // The FSR inputs OptiScaler hooks for a game shipping FSR 2/3 and no DLSS.
    private static readonly string[] _fsrInputs = ["EnableFsr2Inputs", "UseFsr2Inputs", "EnableFsr3Inputs", "UseFsr3Inputs", "EnableFfxInputs", "UseFfxInputs"];

    /// <summary>The file, and what the plan says of it: frame generation left out for a package without its libraries, with the RTX 40 unlock warned of when both are on.</summary>
    public static PlaceFile Of(PlanDraft draft)
    {
        string path = draft.Survey.Beside(KnownFiles.OptiScalerIni);
        ReadOnlyMemory<byte>? shipped = Shipped(draft.Files);
        var ini = IniText.Parse(draft.Survey.Content(path) ?? shipped);
        OptiScalerIniUnset.Apply(draft, ini, shipped);
        Neural(ini, draft.Read);
        Log(ini);
        _ = ini.Set("Hotfix", "CheckForUpdate", "false");
        if (draft.Read.OverlayKey is { } key)
        {
            _ = ini.Set("Menu", "ShortcutKey", string.Create(CultureInfo.InvariantCulture, $"0x{key:X2}"));
        }

        Upscalers(ini, draft.Request.Facts);
        MultiFrame(draft, ini);
        byte[] bytes = ini.ToBytes();
        return PlaceFile.Generated(path, EntryClass.Config, bytes);
    }

    // The file the package ships, once gathered: a new file keeps its comments and defaults.
    private static ReadOnlyMemory<byte>? Shipped(PlanFiles files) =>
        files.Holds(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni) == true ? files.Content(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni) : null;

    // Neural rendering on, the dials the person set, and on a build that runs before super resolution its passes ("auto" is 1
    // there, so 3 passes kept from an earlier install do not stay) and its placement unless the person set it.
    private static void Neural(IniText ini, RouteSettings read)
    {
        _ = ini.Set(NeuralSection, "Enabled", True);
        if (read.ModelResolution is { } percent)
        {
            _ = ini.Set(NeuralSection, "WorkingScale", (percent / 100.0).ToString("0.0#", CultureInfo.InvariantCulture));
        }

        if (read.OptiScalerPreset is { } preset)
        {
            _ = ini.Set(NeuralSection, "Preset", Number((int)preset));
        }

        if (read.OptiScalerStyle is { } style)
        {
            _ = ini.Set(NeuralSection, "Style", Number((int)style));
        }

        if (read.OptiScaler.RunsBeforeSuperResolution)
        {
            _ = ini.Set(NeuralSection, "Passes", read.OptiScalerPasses switch { NeuralPasses.Two => "2", NeuralPasses.Three => "3", _ => "1" });
            _ = ini.SetIfAbsent(NeuralSection, "RunBeforeSR", True);
        }
    }

    // The log the diagnosis reads: on when it is not, at level 2 only where the build left it on auto or said nothing.
    private static void Log(IniText ini)
    {
        if (!string.Equals(ini.Value(LogSection, "LogToFile"), True, StringComparison.OrdinalIgnoreCase))
        {
            _ = ini.Set(LogSection, "LogToFile", True);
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

    // FSR 3.1 frame generation on the upscaler's output, when the package carries its libraries (not known in the preview,
    // which shows the keys); else nothing written, said in a note.
    private static bool FrameGeneration(PlanDraft draft, IniText ini)
    {
        if (FrameGenerationLibraries.Any(library => draft.Files.Holds(ComponentIds.OptiScaler, library) == false))
        {
            draft.Notes.Add(Texts.Text("PlanNoteOptiScalerNoFrameGeneration"));
            return false;
        }

        _ = ini.Set("FrameGen", "Enabled", True).Set("FrameGen", "FGInput", "upscaler").Set("FrameGen", "FGOutput", "fsrfg").Set("OptiFG", "HUDFix", True);
        return true;
    }

    // Frame generation when chosen; wilsjo2's RTX 40 package with its unlock on, and warned of once FSR frame generation went in.
    private static void MultiFrame(PlanDraft draft, IniText ini)
    {
        bool mfg = draft.Read.OptiScaler == OptiScalerBuild.Wilsjo2Mfg;
        if (draft.Read.FrameGeneration && FrameGeneration(draft, ini) && mfg)
        {
            draft.Warnings.Add(Texts.Text("PlanWarningOptiScalerMfgFrameGeneration"));
        }

        if (mfg)
        {
            _ = ini.Set("DLSSG", "AdaMfgUnlock", True);
        }
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The keys of <c>OptiScaler.ini</c> a setting gone back to blank takes back (BridgeConfig's rule): one the previous install of
/// ours wrote goes back to the value the package ships, else to its off value; one we never wrote stays as the person left it.
/// </summary>
internal static class OptiScalerIniUnset
{
    // OptiScaler's own word for "its default", which its shipped file uses for every key it leaves to itself.
    private const string Auto = "auto";
    private const string False = "false";

    /// <summary>Takes back in <paramref name="ini"/> what the previous install wrote and the settings no longer ask for.</summary>
    /// <param name="draft">The plan.</param>
    /// <param name="ini">The file being written.</param>
    /// <param name="shipped">The file the package ships; null when not gathered yet.</param>
    public static void Apply(PlanDraft draft, IniText ini, ReadOnlyMemory<byte>? shipped)
    {
        if (!draft.Survey.PreviousComponents.ContainsKey(ComponentIds.OptiScaler) || draft.Survey.PreviousChoices is not { } before)
        {
            return;
        }

        RouteSettings now = draft.Read;
        var package = IniText.Parse(shipped);
        static bool IsMfg(RouteSettings read) => read.OptiScaler == OptiScalerBuild.Wilsjo2Mfg;
        Back(ini, package, before.FrameGeneration && !now.FrameGeneration, ("FrameGen", "Enabled", False), ("FrameGen", "FGInput", Auto), ("FrameGen", "FGOutput", Auto), ("OptiFG", "HUDFix", False));
        Back(ini, package, IsMfg(before) && !IsMfg(now), ("DLSSG", "AdaMfgUnlock", False));
        Back(ini, package, before.OverlayKey is not null && now.OverlayKey is null, ("Menu", "ShortcutKey", Auto));
        Back(ini, package, before.ModelResolution is not null && now.ModelResolution is null, ("DlssNr", "WorkingScale", Auto));
        Back(ini, package, before.OptiScalerPreset is not null && now.OptiScalerPreset is null, ("DlssNr", "Preset", "0"));
        Back(ini, package, before.OptiScalerStyle is not null && now.OptiScalerStyle is null, ("DlssNr", "Style", "0"));
    }

    // When unset, each key back to the package's value, else to its off value.
    private static void Back(IniText ini, IniText package, bool unset, params (string Section, string Key, string Off)[] keys)
    {
        if (!unset)
        {
            return;
        }

        foreach ((string section, string key, string off) in keys)
        {
            _ = ini.Set(section, key, package.Value(section, key) ?? off);
        }
    }
}
