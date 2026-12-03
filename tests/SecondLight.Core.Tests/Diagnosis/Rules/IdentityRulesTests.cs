using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Install;
using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Rules;

/// <summary>
/// Step 1's rules. <c>identity.nothing-of-ours</c> fires on the corpus's empty folders (025, 031, 043, 055, 084, 119, 194, 203, 327,
/// 761, 897); these are the cases that look the same and must not fire it.
/// </summary>
[TestClass]
public sealed class IdentityRulesTests
{
    private static readonly Lazy<DiagnosisInput> _case025 = new(() => CaseEvidence.Of(ReportCorpus.Case("025")));

    [TestMethod]
    public void A_marker_of_ours_is_not_nothing_of_ours() =>
        Assert.IsNull(IdentityRules.NothingOfOurs.Weigh(Empty(folder => folder with { Markers = [FeedLog.FileName] })));

    [TestMethod]
    public void A_folder_that_could_not_be_listed_is_not_nothing_of_ours() =>
        Assert.IsNull(IdentityRules.NothingOfOurs.Weigh(Empty(folder => folder with { Listed = false })));

    [TestMethod]
    public void An_install_that_crashed_is_not_nothing_of_ours() =>
        Assert.IsNull(IdentityRules.NothingOfOurs.Weigh(Empty(folder => folder with
        {
            FailureNote = new(CaseEvidence.Installed, FailureOperation.Install, FailureKind.Unexpected, null, "crashed", FailureOutcome.RolledBack, null, "1.0.0", null),
        })));

    [TestMethod]
    public void A_folder_whose_reading_failed_is_not_nothing_of_ours() =>
        Assert.IsNull(IdentityRules.NothingOfOurs.Weigh(Empty(new EvidenceReading<FolderEvidence>(null, new IOException("refused")))));

    private static Weighing Empty(Func<FolderEvidence, FolderEvidence> change) => Empty(new EvidenceReading<FolderEvidence>(change(_case025.Value.Folder.Evidence!), null));

    private static Weighing Empty(EvidenceReading<FolderEvidence> folder) => Weighing.Start(_case025.Value with { Folder = folder });
}
