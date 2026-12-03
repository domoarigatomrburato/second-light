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
    public void A_folder_whose_reading_failed_is_not_nothing_of_ours()
    {
        DiagnosisInput input = CaseEvidence.Of(ReportCorpus.Case("025"));

        Assert.IsNull(IdentityRules.NothingOfOurs.Weigh(new(input with { Install = input.Install with { Folder = new(null, new IOException("refused")) } }, null, false, [])));
    }

    // Case 025's empty folder, changed by change.
    private static Weighing Empty(Func<FolderEvidence, FolderEvidence> change)
    {
        DiagnosisInput input = CaseEvidence.Of(ReportCorpus.Case("025"));
        FolderEvidence folder = input.Install.Folder.Evidence!;
        return new(input with { Install = input.Install with { Folder = new(change(folder), null) } }, null, false, []);
    }
}
