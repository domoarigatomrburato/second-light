using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Platform;
using EvidenceDxvkLog = SecondLight.Core.Diagnosis.Evidence.DxvkLog;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's logs, each through its reader's pure <c>Read</c>, written at the case's time after the install.</summary>
internal static class CaseLogs
{
    public static DiagnosisLogs Of(CaseInputs inputs, DateTimeOffset? installed) => Of(inputs.Logs, Dxvk(inputs, installed), installed);

    // Two readers behind a wrapper of their own keep this under the coupling limit.
    public static DiagnosisLogs Of(ReportLogs logs, EvidenceReading<IReadOnlyList<EvidenceDxvkLog>> dxvk, DateTimeOffset? installed) =>
        new(
            Reshade(logs.Reshade, installed),
            Feed(logs.Feed, installed),
            HostLog.Read(Text(logs.Host), installed),
            BridgeLog.Read(Text(logs.Bridge), installed),
            OptiScalerLog.Read(Text(logs.Opti), installed),
            Standalone(logs.Standalone, installed),
            RemixLog.Read(Text(logs.Remix), installed),
            dxvk);

    private static LogReading<ReshadeEvidence> Reshade(ReportLog? log, DateTimeOffset? installed) => ReshadeLog.Read(Text(log), installed);

    private static LogReading<FeedEvidence> Feed(ReportLog? log, DateTimeOffset? installed) => FeedLog.Read(Text(log), installed);

    // A report carries the standalone log only when it is this install's (the replay set no other standalone install).
    private static EvidenceReading<StandaloneReading> Standalone(ReportLog? log, DateTimeOffset? installed) =>
        new(StandaloneLog.Read(Text(log), installed, StandaloneOwner.OnlyThisFolder), null);

    private static EvidenceReading<IReadOnlyList<EvidenceDxvkLog>> Dxvk(CaseInputs inputs, DateTimeOffset? installed) =>
        new([.. (inputs.Folder?.DxvkLogs ?? []).Select(log => new EvidenceDxvkLog(log.Name, FilePresence.Present, CaseEvidence.At(log.LastWrite), LogFreshness.Of(CaseEvidence.At(log.LastWrite), installed)))], null);

    private static LogText Text(ReportLog? log) => log is null ? LogText.Absent : LogText.Of(log.Text, CaseEvidence.At(log.LastWrite));
}
