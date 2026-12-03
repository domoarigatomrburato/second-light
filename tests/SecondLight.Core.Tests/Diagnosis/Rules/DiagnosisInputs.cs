using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Rules;

/// <summary>Inputs built by hand, for the ladder's own tests and for incidents the corpus does not hold.</summary>
internal static class DiagnosisInputs
{
    /// <summary>A listed folder with no record and nothing in it, every log and config absent, nothing known of a session.</summary>
    public static DiagnosisInput Nothing { get; } = new(
        null,
        new(new FolderEvidence(null, null, [], [], null, null, Listed: true), null),
        null,
        CaseLogs.Of(new ReportLogs(null, null, null, null, null, null, null), new([], null), null),
        new(
            new(new ReShadeIniFacts(LogState.Missing, null, OverlaySeen: false), null),
            new(new OptiScalerIniFacts(LogState.Missing, null, null, null), null),
            new(new FeedCfgFacts(LogState.Missing, null), null),
            null),
        new(new([], null), new([], null), ToolElevated: false, Driver: null),
        new(null, PersonsAnswer.None, null));
}
