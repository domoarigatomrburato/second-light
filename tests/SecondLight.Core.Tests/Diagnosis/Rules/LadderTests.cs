using SecondLight.Core.Diagnosis;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Rules;

/// <summary>How the ladder weighs its rules: first verdict wins, added findings accumulate, then the post-pass and the corrections.</summary>
[TestClass]
public sealed class LadderTests
{
    private static readonly VerdictKind _working = VerdictCatalogue.Get("working");
    private static readonly VerdictKind _notStarted = VerdictCatalogue.Get("loaded.not-started");
    private static readonly FindingKind _addonLoaded = FindingCatalogue.Get("reshade.addon-loaded");
    private static readonly FindingKind _frames = FindingCatalogue.Get("feed.frames");

    // Adds a finding, finds the game ran and settles the route.
    private static Rule Adds => new("adds", _ => true, _ => Opinion.Adds(Finding.Of(_addonLoaded, FindingLevel.Ok, null, "ReShade")) with { Ran = true, Route = RouteId.Feeder });

    private static Rule Silent => new("silent", _ => false, _ => throw new InvalidOperationException("a rule whose precondition fails is not weighed"));

    // Decides only once a rule above found the game ran.
    private static Rule Decides =>
        new("decides", weighing => weighing.Ran, _ => Opinion.Says(Verdict.Of(_working), Finding.Of(_frames, FindingLevel.Ok, null, 120L, 119L)) with { NeverRan = true });

    private static Rule Below => new("below", _ => true, _ => Opinion.Says(Verdict.Of(_notStarted)));

    private static DiagnosisInput Input => CaseEvidence.Of(ReportCorpus.Case("025"));

    [TestMethod]
    public void The_first_verdict_wins_over_the_ones_below_it_and_keeps_the_findings_added_above_it()
    {
        DiagnosisResult result = new Ladder([Adds, Silent, Decides, Below], Inconclusive.Rule, [], []).Analyse(Input);

        Assert.AreEqual("decides", result.Rule);
        Assert.AreSame(_working, result.Verdict.Kind);
        Assert.IsTrue(result.Ran);
        Assert.IsTrue(result.NeverRan);
        Assert.AreEqual(RouteId.Feeder, result.Route);
        Assert.AreEqual("reshade.addon-loaded feed.frames", string.Join(' ', result.Findings.Select(finding => finding.Kind.Id)));
    }

    [TestMethod]
    public void With_no_verdict_above_it_the_last_rule_answers()
    {
        DiagnosisResult result = new Ladder([], Inconclusive.Rule, [], []).Analyse(Input);

        Assert.AreEqual("inconclusive", result.Rule);
        Assert.AreEqual("feed.inconclusive-early", result.Verdict.Kind.Id);
        Assert.IsNull(result.Route);
    }

    [TestMethod]
    public void A_last_rule_that_gives_no_verdict_is_a_bug_not_an_answer()
    {
        Ladder ladder = new([], new("adds only", _ => true, _ => Opinion.Adds()), [], []);

        _ = Assert.ThrowsExactly<InvalidOperationException>(() => ladder.Analyse(Input));
    }

    [TestMethod]
    public void The_post_pass_runs_before_the_corrections_and_a_correction_that_replaces_the_verdict_is_the_rule()
    {
        List<string> order = [];
        Ladder ladder = new(
            [],
            Inconclusive.Rule,
            [new("post-pass", (_, result) => { order.Add("post-pass"); return result with { Findings = [.. result.Findings, Finding.Of(_addonLoaded, FindingLevel.Warn, null, "x")] }; })],
            [
                new("answer", (_, result) => { order.Add("answer"); return result with { Verdict = Verdict.Of(_notStarted) }; }),
                new("fault", (_, _) => { order.Add("fault"); return null; }),
            ]);

        DiagnosisResult result = ladder.Analyse(Input);

        Assert.AreEqual("post-pass answer fault", string.Join(' ', order));
        Assert.AreEqual("answer", result.Rule);
        Assert.AreSame(_notStarted, result.Verdict.Kind);
        Assert.HasCount(1, result.Findings);
    }

    [TestMethod]
    public void A_correction_that_keeps_the_verdict_leaves_the_rule_that_gave_it()
    {
        Ladder ladder = new([], Inconclusive.Rule, [], [new("finding only", (_, result) => result with { Findings = [] })]);

        Assert.AreEqual("inconclusive", ladder.Analyse(Input).Rule);
    }

    [TestMethod]
    public void A_verdict_or_a_finding_with_the_wrong_count_of_values_is_refused_where_it_is_made()
    {
        _ = Assert.ThrowsExactly<ArgumentException>(() => Verdict.Of(_working, "extra"));
        _ = Assert.ThrowsExactly<ArgumentException>(() => Finding.Of(_addonLoaded, FindingLevel.Ok, null));
    }
}
