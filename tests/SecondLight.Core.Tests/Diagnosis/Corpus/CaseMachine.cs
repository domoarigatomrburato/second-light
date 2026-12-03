using System.Globalization;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's machine facts, the game's configs as the files list shows them, and its session: the sighting, the answer, the fault.</summary>
internal static class CaseMachine
{
    // Where the case's game folder is said to be: the sighting's image path is under it.
    private const string GameFolder = @"C:\Games\Case";

    public static MachineEvidence Of(CaseInputs inputs)
    {
        ReportMachine machine = inputs.Machine;
        CompatibilityFlags[] flags =
        [
            .. machine.ExeFlags.Select(list => new CompatibilityFlags(list.AllUsers ? RegistryRoot.LocalMachine : RegistryRoot.CurrentUser, RegistryView.Registry64, list.Flags)),
        ];
        VulkanLayerRegistration[] layers =
        [
            .. (inputs.Folder?.Layers ?? []).Where(layer => layer.State.StartsWith("registered", StringComparison.Ordinal)).SelectMany(layer => Layer(layer, machine.LayerOnMachineList)),
        ];
        return new(new(flags, null), new(layers, null), machine.ToolElevated, inputs.Header.Driver);
    }

    // The configs are read off the files list and the header; the walk of the game's writes is not in a report.
    public static GameFiles Files(CaseInputs inputs)
    {
        string? addonSwitch = inputs.Folder?.AddonSwitch is { } line && line.Split('=', 2) is [_, var value] ? value : null;
        double? workArea = inputs.Header.WorkArea is { } area && double.TryParse(area.TrimEnd('%'), CultureInfo.InvariantCulture, out double percent) ? percent : null;
        return new(
            new(new ReShadeIniFacts(State(inputs, "ReShade.ini"), addonSwitch, OverlaySeen: false), null),
            new(new OptiScalerIniFacts(State(inputs, "OptiScaler.ini"), null, null, null), null),
            new(new FeedCfgFacts(workArea is null ? LogState.Missing : LogState.Read, workArea), null),
            null);
    }

    public static SessionEvidence Session(CaseInputs inputs) => new(
        inputs.Sighting is { } sighting ? Sighting(sighting, inputs.Header.Exe) : null,
        inputs.Answers.Answer,
        inputs.Header.WindowsEvent is { } fault ? new WindowsFault(fault.Exe, fault.Module, fault.Code, CaseEvidence.At(fault.At)) : null);

    private static Sighting Sighting(ReportSighting sighting, string? exe)
    {
        string name = sighting.Process ?? exe ?? "Game.exe";
        string image = sighting.RanFrom switch
        {
            null => $@"{GameFolder}\{name}",
            "outside the game folder" => $@"D:\Elsewhere\{name}",
            { } relative => $@"{GameFolder}\{relative.Replace('/', '\\')}",
        };
        return new(CaseEvidence.At(sighting.At), image, sighting.Refused, sighting.Modules ?? 0, sighting.Ours, sighting.Elsewhere, [.. sighting.OursNotLoaded, .. sighting.AlsoWritten], sighting.Graphics);
    }

    private static LogState State(CaseInputs inputs, string name) =>
        inputs.Folder?.Files.Any(file => file.Present && file.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) == true ? LogState.Read : LogState.Missing;

    // A registered layer line: on the person's list, and on the machine's too when the line says so.
    private static IEnumerable<VulkanLayerRegistration> Layer(FolderLine layer, bool onMachineList)
    {
        bool bits32 = layer.Name.Contains("32-bit", StringComparison.Ordinal);
        string manifest = bits32 ? @"C:\ProgramData\ReShade\ReShade32.json" : @"C:\ProgramData\ReShade\ReShade64.json";
        yield return new(RegistryRoot.CurrentUser, RegistryView.Registry64, manifest, Enabled: true, ManifestThere: true, Fits64: !bits32, Fits32: bits32);
        if (onMachineList)
        {
            yield return new(RegistryRoot.LocalMachine, bits32 ? RegistryView.Registry32 : RegistryView.Registry64, manifest, Enabled: true, ManifestThere: true, Fits64: !bits32, Fits32: bits32);
        }
    }
}
