using SecondLight.Core.Diagnosis;
using SecondLight.Core.Diagnosis.Rules;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Diagnosis.Rules;

/// <summary>How the ladder weighs its rules: first verdict wins, added findings accumulate, then the post-pass and the corrections.</summary>
[TestClass]
public sealed class LadderTests
{
    private static readonly VerdictKind _working = VerdictCatalogue.Get("working");
    private static readonly VerdictKind _notStarted = VerdictCatalogue.Get("loaded.not-started");
    private static readonly VerdictKind _inconclusive = VerdictCatalogue.Get("feed.inconclusive-early");
    private static readonly FindingKind _addonLoaded = FindingCatalogue.Get("reshade.addon-loaded");
    private static readonly FindingKind _frames = FindingCatalogue.Get("feed.frames");

    // Adds a finding, finds the game ran and settles the route.
    private static Rule Adds => new("adds", _ => Opinion.Adds(Finding.Of(_addonLoaded, FindingLevel.Ok, null, "ReShade")) with { Ran = true, Route = RouteId.Feeder });

    private static Rule Silent => new("silent", _ => null);

    // Decides only once a rule above found the game ran.
    private static Rule Decides =>
        new("decides", weighing => weighing.Ran ? Opinion.Says(Verdict.Of(_working), Finding.Of(_frames, FindingLevel.Ok, null, 120L, 119L)) with { NeverRan = true } : null);

    private static Rule Below => new("below", _ => Opinion.Says(Verdict.Of(_notStarted)));

    private static Rule Last => new("last", _ => Opinion.Says(Verdict.Of(_inconclusive)));

    [TestMethod]
    public void The_first_verdict_wins_over_the_ones_below_it_and_keeps_the_findings_added_above_it()
    {
        DiagnosisResult result = new Ladder([Adds, Silent, Decides, Below, Last], []).Analyse(DiagnosisInputs.Nothing);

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
        DiagnosisResult result = new Ladder([Silent, Last], []).Analyse(DiagnosisInputs.Nothing);

        Assert.AreEqual("last", result.Rule);
        Assert.IsNull(result.Route);
    }

    [TestMethod]
    public void A_ladder_whose_rules_give_no_verdict_is_a_bug_not_an_answer() =>
        _ = Assert.ThrowsExactly<InvalidOperationException>(() => new Ladder([Silent, new("adds only", _ => Opinion.Adds())], []).Analyse(DiagnosisInputs.Nothing));

    [TestMethod]
    public void The_steps_after_the_ladder_run_in_order_and_one_that_replaces_the_verdict_is_the_rule()
    {
        List<string> order = [];
        Ladder ladder = new(
            [Last],
            [
                new("post-pass", (_, result) => { order.Add("post-pass"); return result with { Findings = [Finding.Of(_addonLoaded, FindingLevel.Warn, null, "x")] }; }),
                new("answer", (_, result) => { order.Add("answer"); return result with { Verdict = Verdict.Of(_notStarted) }; }),
                new("fault", (_, result) => { order.Add("fault"); return result; }),
            ]);

        DiagnosisResult result = ladder.Analyse(DiagnosisInputs.Nothing);

        Assert.AreEqual("post-pass answer fault", string.Join(' ', order));
        Assert.AreEqual("answer", result.Rule);
        Assert.AreSame(_notStarted, result.Verdict.Kind);
        Assert.HasCount(1, result.Findings);
    }

    [TestMethod]
    public void A_step_after_the_ladder_that_keeps_the_verdict_leaves_the_rule_that_gave_it() =>
        Assert.AreEqual("last", new Ladder([Last], [new("findings only", (_, result) => result with { Findings = [] })]).Analyse(DiagnosisInputs.Nothing).Rule);

    [TestMethod]
    public void A_step_after_the_ladder_that_rebuilds_the_same_verdict_leaves_the_rule_that_gave_it() =>
        Assert.AreEqual("last", new Ladder([Last], [new("rebuilds", (_, result) => result with { Verdict = Verdict.Of(_inconclusive) })]).Analyse(DiagnosisInputs.Nothing).Rule);

    [TestMethod]
    public void A_verdict_or_a_finding_with_the_wrong_count_of_values_is_refused_where_it_is_made()
    {
        _ = Assert.ThrowsExactly<ArgumentException>(() => Verdict.Of(_working, "extra"));
        _ = Assert.ThrowsExactly<ArgumentException>(() => Finding.Of(_addonLoaded, FindingLevel.Ok, null));
    }

    [TestMethod]
    public void The_diagnosis_s_ladder_ends_on_inconclusive_when_nothing_above_decides()
    {
        DiagnosisResult result = Ladder.Diagnosis.Analyse(DiagnosisInputs.Nothing with { Folder = new(null, new IOException("refused")) });

        Assert.AreEqual("inconclusive", result.Rule);
        Assert.AreSame(_inconclusive, result.Verdict.Kind);
    }
}
