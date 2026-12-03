using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Graphics;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's folder evidence, through the folder reader's pure seam, from what the case's files list shows.</summary>
internal static class CaseFolder
{
    public static FolderEvidence Of(CaseInputs inputs, RecordedInstall? recorded)
    {
        FolderFile[] present = [.. (inputs.Folder?.Files ?? []).Where(file => file.Present)];
        string? model = present.Select(file => file.Name).FirstOrDefault(name => PathParts.Split(name) is [var runtime, KnownFiles.NeuralRendering] && runtime.EndsWith(".trex", StringComparison.OrdinalIgnoreCase));
        return FolderReader.Of(recorded, null, new(Files(inputs, present), Remix(inputs.Folder), model, ModelKnown: true, Presence(present)));
    }

    // The files directly in the folder, as the production listing has them, with the logs the case carries: a log is a file there too.
    private static string[] Files(CaseInputs inputs, FolderFile[] present) =>
    [
        .. present.Select(file => file.Name).Where(name => PathParts.Split(name).Length == 1),
        .. inputs.Logs.Feed is null ? [] : new[] { FeedLog.FileName },
        .. inputs.Logs.Opti is null ? [] : new[] { OptiScalerLog.FileName },
    ];

    // The ".trex" line: "found at <path>", or MISSING.
    private static string? Remix(ReportFolder? folder) =>
        folder?.Settings.FirstOrDefault(line => line.Name == ".trex") is { } line && !line.State.StartsWith("MISSING", StringComparison.OrdinalIgnoreCase)
            ? line.State.Replace("found at ", "", StringComparison.Ordinal)
            : null;

    // A placed entry is there when the case lists its file as present.
    private static Func<string, FilePresence> Presence(FolderFile[] present)
    {
        HashSet<string> there = [with(StringComparer.OrdinalIgnoreCase), .. present.Select(file => file.Name.Replace('\\', '/'))];
        return full => there.Contains(Path.GetRelativePath(CaseRecord.GameFolder, full).Replace('\\', '/')) ? FilePresence.Present : FilePresence.Absent;
    }
}
