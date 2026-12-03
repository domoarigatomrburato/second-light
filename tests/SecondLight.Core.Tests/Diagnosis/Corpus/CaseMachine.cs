using System.Globalization;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's machine facts, and the game's configs as the files list shows them.</summary>
internal static class CaseMachine
{
    public static MachineEvidence Of(CaseInputs inputs)
    {
        ReportMachine machine = inputs.Machine;
        CompatibilityFlags[] flags =
        [
            .. machine.ExeFlags.Select(list => new CompatibilityFlags(list.AllUsers ? RegistryRoot.LocalMachine : RegistryRoot.CurrentUser, RegistryView.Registry64, list.Flags)),
        ];
        VulkanLayerRegistration[] layers =
        [
            .. (inputs.Folder?.Layers ?? []).Where(layer => layer.State.StartsWith("registered", StringComparison.Ordinal)).SelectMany(Layer),
        ];
        return new(new(flags, null), new(layers, null), machine.ToolElevated, inputs.Header.Driver);
    }

    // The configs are read off the files list and the header; the walk of the game's writes is not in a report.
    public static GameFiles Files(CaseInputs inputs)
    {
        string? addonSwitch = inputs.Folder?.AddonSwitch is { } line && line.Split('=', 2) is [_, var value] ? value : null;
        double? workArea = inputs.Header.WorkArea is { } area && double.TryParse(area.TrimEnd('%'), CultureInfo.InvariantCulture, out double percent) ? percent : null;
        return new(
            new(new ReShadeIniFacts(State(inputs, PlanNames.ReShadeIni), addonSwitch, OverlaySeen: false), null),
            new(new OptiScalerIniFacts(State(inputs, KnownFiles.OptiScalerIni), null, null, null), null),
            new(new FeedCfgFacts(workArea is null ? LogState.Missing : LogState.Read, workArea), null),
            null);
    }

    private static LogState State(CaseInputs inputs, string name) =>
        inputs.Folder?.Files.Any(file => file.Present && file.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) == true ? LogState.Read : LogState.Missing;

    // A registered layer line: a row the person's list holds, and the machine's too when this line says the layer is on it.
    private static IEnumerable<VulkanLayerRegistration> Layer(FolderLine layer)
    {
        bool bits32 = layer.Name.Contains("32-bit", StringComparison.Ordinal);
        string manifest = bits32 ? ReShadeInstaller.Manifest32 : ReShadeInstaller.Manifest64;
        yield return new(RegistryRoot.CurrentUser, RegistryView.Registry64, manifest, Enabled: true, ManifestThere: true, Fits64: !bits32, Fits32: bits32);
        if (layer.State.Contains("machine's list", StringComparison.Ordinal))
        {
            yield return new(RegistryRoot.LocalMachine, bits32 ? RegistryView.Registry32 : RegistryView.Registry64, manifest, Enabled: true, ManifestThere: true, Fits64: !bits32, Fits32: bits32);
        }
    }
}
