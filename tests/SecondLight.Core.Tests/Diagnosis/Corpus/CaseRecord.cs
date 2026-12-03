using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>The record install's reader would answer for a case, and its replay.</summary>
internal static class CaseRecord
{
    public static RecordedInstall? Of(CaseInputs inputs)
    {
        (RecordState State, InstallState Answer)? states = inputs.Record.State switch
        {
            ReportRecordState.Installing => (RecordState.Installing, InstallState.Installing),
            ReportRecordState.Removing => (RecordState.Removing, InstallState.Removing),
            ReportRecordState.Installed => (RecordState.Installed, InstallState.Installed),
            _ => null,
        };
        if (states is not { } state)
        {
            return null;
        }

        string exe = inputs.Header.Exe ?? "Game.exe";
        InstallRecord record = new(1, inputs.Header.Version ?? "", state.State, "", new RecordedGame([exe]), new Dictionary<string, string>(), Entries(inputs), [], [], [], [], [], [], []);
        return new RecordedInstall(state.Answer, [exe]) { Record = record };
    }

    // Install types the replay; the case gives its route, bitness and API, and nothing of the choices yet.
    public static InstallReplay? Replay(CaseInputs inputs) =>
        inputs.Record.State != ReportRecordState.None && RouteIds.TryParse(inputs.Header.Route, out RouteId route)
            ? new(
                route,
                RouteSettings.Default,
                inputs.Header.Bitness == 32 ? Bitness.Bits32 : Bitness.Bits64,
                Enum.TryParse(inputs.Header.Api, out GraphicsApi api) ? api : GraphicsApi.Unknown,
                GameSource.Manual)
            : null;

    private static RecordEntry[] Entries(CaseInputs inputs) =>
    [
        .. (inputs.Folder?.Files ?? []).Select(file => new RecordEntry(
            file.Name.Replace('\\', '/'), Path.GetExtension(file.Name) is ".ini" or ".cfg" ? EntryClass.Config : EntryClass.Component, EntryState.Written, null, null)),
    ];
}
