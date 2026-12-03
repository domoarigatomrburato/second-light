using System.Collections.Frozen;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// The ladder over the corpus: every case reaches its expected answer (verdict id, stage, ran, never ran, route, findings by id and
/// level in order), except the cases <c>Pending.txt</c> lists, which must still differ so a case that starts to pass leaves the list.
/// </summary>
[TestClass]
public sealed class LadderCorpusTests
{
    // "<case> <ladder step expected to reach it>" per line.
    private static readonly Lazy<FrozenSet<string>> _pending = new(() =>
        File.ReadAllLines(Path.Join(ReportCorpus.Root, "Pending.txt")).Select(line => line.Split(' ')[0]).Where(id => id.Length > 0).ToFrozenSet(StringComparer.Ordinal));

    public static IEnumerable<object[]> Cases() => ReportCorpus.CaseNames.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void A_case_reaches_its_expected_answer_unless_it_is_pending(string name)
    {
        CorpusCase corpusCase = ReportCorpus.Case(name);

        DiagnosisResult result = Ladder.Diagnosis.Analyse(CaseEvidence.Of(corpusCase));

        string expected = Shown(corpusCase.Expected);
        string actual = Shown(result);
        if (_pending.Value.Contains(name))
        {
            Assert.AreNotEqual(expected, actual, $"case {name} now reaches its answer through {result.Rule}: take it off Pending.txt");
        }
        else
        {
            Assert.AreEqual(expected, actual, $"case {name}, rule {result.Rule}:\n{SideBySide(expected, actual)}");
        }
    }

    [TestMethod]
    public void The_pending_list_names_only_cases() =>
        Assert.IsEmpty(_pending.Value.Except(ReportCorpus.CaseNames, StringComparer.Ordinal));

    // The baseline spells an unknown route "" or the reference's "-", and once puts that dash before an id.
    private static string Shown(CaseExpected expected) =>
        Shown(
            expected.VerdictId,
            expected.Stage,
            expected.Ran,
            expected.NeverRan,
            expected.Route is "-" ? "" : ReportReader.Route(expected.Route) ?? "",
            expected.Findings.Select(finding => $"{Enum.Parse<FindingLevel>(finding.Level, ignoreCase: true)} {finding.Id}"));

    private static string Shown(DiagnosisResult result) =>
        Shown(
            result.Verdict.Kind.Id,
            result.Verdict.Kind.Stage.ToString(),
            result.Ran,
            result.NeverRan,
            result.Route is { } route ? route.Id() : "",
            result.Findings.Select(finding => $"{finding.Level} {finding.Kind.Id}"));

    private static string Shown(string verdict, string stage, bool ran, bool neverRan, string route, IEnumerable<string> findings) =>
        string.Join('\n', [$"verdict {verdict}", $"stage {stage}", $"ran {ran}", $"never ran {neverRan}", $"route {route}", .. findings.Select(finding => $"finding {finding}")]);

    private static string SideBySide(string expected, string actual)
    {
        string[] left = expected.Split('\n');
        string[] right = actual.Split('\n');
        int width = left.Max(line => line.Length) + 2;
        return string.Join('\n', Enumerable.Range(0, Math.Max(left.Length, right.Length))
            .Select(at => $"{(at < left.Length ? left[at] : "").PadRight(width)}| {(at < right.Length ? right[at] : "")}")
            .Prepend($"{"expected".PadRight(width)}| actual"));
    }
}
