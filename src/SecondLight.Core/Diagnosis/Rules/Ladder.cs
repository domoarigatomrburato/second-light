namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// The diagnosis as one ordered list (diagnosis.md, "The order evidence is weighed in"): first verdict wins, added findings
/// accumulate. Changed from the reference: the post-pass and the callers' corrections run inside the one <see cref="Analyse"/>, where
/// the reference kept three drifting copies of the crash correction on the callers' side.
/// </summary>
/// <param name="rules">Steps 1 to 10 in the spec's order; the last must always give a verdict.</param>
/// <param name="after">Step 11, then step 12: the person's answer, then the Windows fault.</param>
internal sealed class Ladder(IReadOnlyList<Rule> rules, IReadOnlyList<Correction> after)
{
    private static readonly VerdictKind _inconclusive = VerdictCatalogue.Get("feed.inconclusive-early");

    // Step 9.5's "else inconclusive", last so every input gets a verdict; c4 moves it into step 9's group.
    private static readonly Rule _elseInconclusive = new("inconclusive", _ => Opinion.Says(Verdict.Of(_inconclusive)));

    public static Ladder Diagnosis { get; } = new([IdentityRules.NothingOfOurs, _elseInconclusive], []);

    /// <exception cref="InvalidOperationException">The last rule gave no verdict.</exception>
    public DiagnosisResult Analyse(DiagnosisInput input)
    {
        var weighing = Weighing.Start(input);
        List<Finding> findings = [];
        foreach (Rule rule in rules)
        {
            if (rule.Weigh(weighing) is not { } opinion)
            {
                continue;
            }

            findings.AddRange(opinion.Findings);
            weighing = weighing with { Route = opinion.Route ?? weighing.Route, Ran = weighing.Ran || opinion.Ran, Findings = findings };
            if (opinion.Verdict is { } verdict)
            {
                return Corrected(input, new(verdict, weighing.Ran, opinion.NeverRan, weighing.Route, findings, rule.Name));
            }
        }

        throw new InvalidOperationException("the ladder's last rule gave no verdict");
    }

    private DiagnosisResult Corrected(DiagnosisInput input, DiagnosisResult answer)
    {
        foreach (Correction step in after)
        {
            answer = step.Correct(input, answer);
        }

        return answer;
    }
}
