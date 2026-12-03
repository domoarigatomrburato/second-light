using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Platform;
using EvidenceDxvkLog = SecondLight.Core.Diagnosis.Evidence.DxvkLog;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>A case's logs, each through its reader's pure <c>Read</c>, written at the case's time after the install.</summary>
internal static class CaseLogs
{
    public static DiagnosisLogs Of(CaseInputs inputs, DateTimeOffset? installed)
    {
        ReportLogs logs = inputs.Logs;
        return new(
            Reshade(logs.Reshade, installed),
            Feed(logs.Feed, installed),
            Host(logs.Host, installed),
            Bridge(logs.Bridge, installed),
            OptiScaler(logs.Opti, installed),
            Standalone(logs.Standalone, installed),
            Remix(logs.Remix, installed),
            Dxvk(inputs, installed));
    }

    private static LogReading<ReshadeEvidence> Reshade(ReportLog? log, DateTimeOffset? installed) => ReshadeLog.Read(Text(log), installed);

    private static LogReading<FeedEvidence> Feed(ReportLog? log, DateTimeOffset? installed) => FeedLog.Read(Text(log), installed);

    private static LogReading<HostEvidence> Host(ReportLog? log, DateTimeOffset? installed) => HostLog.Read(Text(log), installed);

    private static LogReading<BridgeEvidence> Bridge(ReportLog? log, DateTimeOffset? installed) => BridgeLog.Read(Text(log), installed);

    private static LogReading<SessionLines> OptiScaler(ReportLog? log, DateTimeOffset? installed) => OptiScalerLog.Read(Text(log), installed);

    private static LogReading<SessionLines> Remix(ReportLog? log, DateTimeOffset? installed) => RemixLog.Read(Text(log), installed);

    // A report carries the standalone log only when it is this install's (the replay set no other standalone install).
    private static EvidenceReading<StandaloneReading> Standalone(ReportLog? log, DateTimeOffset? installed) =>
        new(StandaloneLog.Read(Text(log), installed, StandaloneOwner.OnlyThisFolder), null);

    private static EvidenceReading<IReadOnlyList<EvidenceDxvkLog>> Dxvk(CaseInputs inputs, DateTimeOffset? installed) =>
        new([.. (inputs.Folder?.DxvkLogs ?? []).Select(log => new EvidenceDxvkLog(log.Name, FilePresence.Present, CaseEvidence.At(log.LastWrite), LogFreshness.Of(CaseEvidence.At(log.LastWrite), installed)))], null);

    private static LogText Text(ReportLog? log) => log is null ? LogText.Absent : LogText.Of(log.Text, CaseEvidence.At(log.LastWrite));
}
