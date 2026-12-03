using System.Text.Json;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Records;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// A case's inputs as the diagnosis takes them, without the disk: the case's relative times anchored at <see cref="Installed"/>,
/// the record (<see cref="CaseRecord"/>), the folder (<see cref="CaseFolder"/>), the logs (<see cref="CaseLogs"/>), the machine and the game's files (<see cref="CaseMachine"/>).
/// </summary>
internal static class CaseEvidence
{
    public static readonly DateTimeOffset Installed = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static DiagnosisInput Of(CorpusCase corpusCase)
    {
        CaseInputs inputs = Inputs(corpusCase);
        RecordedInstall? recorded = CaseRecord.Of(inputs);
        DateTimeOffset? installed = recorded is null ? null : Installed;
        return new(
            installed,
            new(CaseFolder.Of(inputs, recorded), null),
            inputs.AntiCheat,
            CaseLogs.Of(inputs, installed),
            CaseMachine.Files(inputs),
            CaseMachine.Of(inputs),
            CaseSession.Of(inputs));
    }

    private static CaseInputs Inputs(CorpusCase corpusCase) =>
        corpusCase.Inputs.Deserialize<CaseInputs>(CaseInputs.Json) ?? throw new InvalidDataException($"case {corpusCase.Id} has no inputs");

    public static DateTimeOffset At(int seconds) => Installed.AddSeconds(seconds);
}
