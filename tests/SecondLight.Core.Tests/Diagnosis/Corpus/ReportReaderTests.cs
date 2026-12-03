using System.Text.Json;
using System.Text.Json.Nodes;
using SecondLight.Core.Diagnosis;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>Every case is what its report reads as today, so a case is regenerated from its report and never edited by hand.</summary>
[TestClass]
public sealed class ReportReaderTests
{
    private static readonly string[] _levels = ["ok", "warn", "bad", "info"];

    public static IEnumerable<object[]> Cases() => ReportCorpus.Cases();

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void A_report_reads_as_its_case_inputs(string name)
    {
        var corpusCase = CorpusCase.Named(name);
        string report = ReportCorpus.Report(name);

        JsonNode parsed = JsonSerializer.SerializeToNode(ReportReader.Parse(report), CaseInputs.Json)!;

        Assert.IsTrue(
            JsonNode.DeepEquals(corpusCase.Inputs, parsed),
            $"report {name} reads as\n{parsed.ToJsonString(CaseInputs.Json)}\nand its case holds\n{corpusCase.Inputs.ToJsonString(CaseInputs.Json)}");
        Assert.AreEqual($"Reports/{name}.md", corpusCase.Source);
        Assert.AreEqual(corpusCase.Printed ?? "", ReportReader.Printed(report));
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void A_case_expects_a_catalogued_verdict_at_its_stage(string name)
    {
        CaseExpected expected = CorpusCase.Named(name).Expected;

        VerdictKind kind = VerdictCatalogue.Get(expected.VerdictId);

        Assert.AreEqual(kind.Stage.ToString(), expected.Stage);
        foreach (CaseFinding finding in expected.Findings)
        {
            CollectionAssert.Contains(_levels, finding.Level, $"case {name}");
            Assert.IsTrue(CatalogueTexts.IsWellFormedId(finding.Id), $"case {name}: {finding.Id}");
        }
    }

    [TestMethod]
    public void A_redacted_report_reads_as_the_same_case_with_the_redaction()
    {
        string report = ReportCorpus.Report("511");
        string unredacted = report.Replace(@"\Users\<user>\", @"\Users\quasar\", StringComparison.Ordinal);

        Assert.AreEqual(
            JsonSerializer.Serialize(ReportReader.Parse(unredacted), CaseInputs.Json).Replace(@"\\Users\\quasar\\", @"\\Users\\<user>\\", StringComparison.Ordinal),
            JsonSerializer.Serialize(ReportReader.Parse(report), CaseInputs.Json));
    }
}
