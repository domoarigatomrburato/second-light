using System.Text.Json;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>The record install's reader would answer for a case, its replay written onto it as an install writes it.</summary>
internal static class CaseRecord
{
    // Where the case's game folder is said to be: the record's entries are relative to it. Nothing on the disk is read there.
    public static readonly string GameFolder = Path.GetFullPath(Path.Join(Path.GetTempPath(), "second-light-corpus-case"));

    public static RecordedInstall? Of(CaseInputs inputs)
    {
        if (inputs.Record.State is not { } state)
        {
            return null;
        }

        string exe = inputs.Header.Exe ?? "Game.exe";
        InstallRecord record = Recorded.Install("", Entries(inputs)) with
        {
            State = state switch
            {
                InstallState.Installing => RecordState.Installing,
                InstallState.Removing => RecordState.Removing,
                _ => RecordState.Installed,
            },
            Game = new RecordedGame([exe]),
        };
        return new RecordedInstall(state, [exe]) { Record = WithReplay(record, inputs.Header), GameFolder = GameFolder };
    }

    // The case's route, bitness and API, none of its choices yet; a route the header does not name (the reference's "-") stays
    // in the record as written, so the replay reads as unknown.
    private static InstallRecord WithReplay(InstallRecord record, ReportHeader header) =>
        RouteIds.TryParse(header.Route, out RouteId route)
            ? new InstallReplay(
                route,
                RouteSettings.Default,
                header.Bitness == 32 ? Bitness.Bits32 : Bitness.Bits64,
                Enum.TryParse(header.Api, out GraphicsApi api) ? api : GraphicsApi.Unknown,
                GameSource.Manual).Onto(record)
            : record with { Route = JsonSerializer.SerializeToElement(header.Route ?? "", CaseInputs.Json) };

    // The files this install wrote: a runtime the dlss page swapped or updated is that page's, the game's own copy kept beside it.
    // A list may name one path in both slash styles (#367); the record holds it once.
    private static RecordEntry[] Entries(CaseInputs inputs) =>
    [
        .. (inputs.Folder?.Files ?? [])
            .Where(file => !file.State.Contains("updated on the dlss page", StringComparison.Ordinal) && !file.State.Contains("swapped to", StringComparison.Ordinal))
            .Select(file => file.Name.Replace('\\', '/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => Recorded.Ours(path) with { Class = Path.GetExtension(path) is ".ini" or ".cfg" ? EntryClass.Config : EntryClass.Component }),
    ];
}
