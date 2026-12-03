using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's folder evidence, from its files list.</summary>
internal static class CaseFolder
{
    public static InstallEvidence Install(CaseInputs inputs, RecordedInstall? recorded) =>
        new(new(Of(inputs, recorded), null), CaseRecord.Replay(inputs), inputs.AntiCheat);

    private static FolderEvidence Of(CaseInputs inputs, RecordedInstall? recorded)
    {
        FolderFile[] files = [.. inputs.Folder?.Files ?? []];
        HashSet<string> names = Names(inputs, files);
        string? remix = Remix(inputs.Folder);
        RecordedFile[] placed =
        [
            .. (recorded?.Record?.Entries ?? []).Zip(files, (entry, file) => new RecordedFile(entry, file.Present ? FilePresence.Present : FilePresence.Absent)),
        ];
        return new(recorded, null, placed, [.. FolderReader.MarkerNames.Where(names.Contains)], FolderReader.RouteOffFiles(names, remix), remix, Listed: true);
    }

    private static string? Remix(ReportFolder? folder) =>
        folder?.Settings.Any(line => line.Name == ".trex" && !line.State.StartsWith("MISSING", StringComparison.OrdinalIgnoreCase)) == true ? ".trex" : null;

    // The files there by name, with the logs the case carries: a log is a file in the folder too.
    private static HashSet<string> Names(CaseInputs inputs, FolderFile[] files)
    {
        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase), .. files.Where(file => file.Present).Select(file => PathParts.FileName(file.Name))];
        if (inputs.Logs.Feed is not null)
        {
            _ = names.Add(FeedLog.FileName);
        }

        if (inputs.Logs.Opti is not null)
        {
            _ = names.Add(OptiScalerLog.FileName);
        }

        return names;
    }
}
