using SecondLight.Core.Diagnosis;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>The corpus as a whole: a case per report, and the verdict catalogue cut to what the corpus exercises.</summary>
[TestClass]
public sealed class CorpusTests
{
    // Verdicts a typed input produces whatever the corpus holds: the install failure note's kinds, the bordered window, and the
    // person's "the logs show an earlier session that ran; this time it never started".
    private static readonly string[] _typedInput =
    [
        "install.crashed", "install.disk-full", "install.stopped-by-reason", "install.net-stopped", "install.unfinished", "uninstall.incomplete",
        "unseen.bordered-window", "answer.ran-earlier-never-started",
    ];

    [TestMethod]
    public void Every_report_has_its_case() =>
        CollectionAssert.AreEqual(
            ReportCorpus.Reports().Select(row => row[0]).ToArray(),
            ReportCorpus.Cases().Select(row => row[0]).ToArray());

    [TestMethod]
    public void The_catalogue_holds_the_verdicts_the_corpus_expects_and_the_typed_ones()
    {
        string[] expected = [.. ReportCorpus.Cases().Select(row => CorpusCase.Named((string)row[0]).Expected.VerdictId)];

        CollectionAssert.AreEquivalent(
            expected.Concat(_typedInput).Distinct(StringComparer.Ordinal).ToArray(),
            VerdictCatalogue.All.Select(kind => kind.Id).ToArray());
    }
}
