using SecondLight.Core.Diagnosis.Rules;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's session: the sighting, the person's answer and the Windows fault.</summary>
internal static class CaseSession
{
    public static SessionEvidence Of(CaseInputs inputs) => new(
        inputs.Sighting is { } sighting ? Sighting(sighting, inputs.Header.Exe) : null,
        inputs.Answers.Answer,
        inputs.Header.WindowsEvent is { } fault ? new WindowsFault(fault.Exe, fault.Module, fault.Code, CaseEvidence.At(fault.At)) : null);

    private static Sighting Sighting(ReportSighting sighting, string? exe)
    {
        string name = sighting.Process ?? exe ?? "Game.exe";
        string image = sighting.RanFrom switch
        {
            null => Path.Join(CaseRecord.GameFolder, name),
            "outside the game folder" => Path.Join(Path.GetTempPath(), "elsewhere", name),
            { } relative => Path.Join(CaseRecord.GameFolder, relative),
        };
        return new(CaseEvidence.At(sighting.At), image, sighting.Refused, sighting.Modules ?? 0, sighting.Ours, sighting.Elsewhere, [.. sighting.OursNotLoaded, .. sighting.AlsoWritten], sighting.Graphics);
    }
}
