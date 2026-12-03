namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// The diagnosis as one ordered list (diagnosis.md, "The order evidence is weighed in"): first verdict wins, added findings
/// accumulate. Changed from the reference: the post-pass and the callers' corrections run inside the one <see cref="Analyse"/>, where
/// the reference kept three drifting copies of the crash correction on the callers' side.
/// </summary>
/// <param name="rules">Steps 1 to 10, in the spec's order.</param>
/// <param name="last">Answers when no rule above gave a verdict; it must always give one.</param>
/// <param name="postPass">Step 11.</param>
/// <param name="corrections">Step 12: the person's answer, then the Windows fault.</param>
internal sealed class Ladder(IReadOnlyList<Rule> rules, Rule last, IReadOnlyList<Correction> postPass, IReadOnlyList<Correction> corrections)
{
    private readonly Correction[] _after = [.. postPass, .. corrections];

    public static Ladder Diagnosis { get; } = new([IdentityRules.NothingOfOurs], Inconclusive.Rule, postPass: [], corrections: []);

    /// <exception cref="InvalidOperationException">The last rule gave no verdict.</exception>
    public DiagnosisResult Analyse(DiagnosisInput input)
    {
        Weighing weighing = new(input, null, false, []);
        foreach (Rule rule in rules.Append(last))
        {
            if (rule.Weigh(weighing) is not { } opinion)
            {
                continue;
            }

            weighing = weighing with
            {
                Route = opinion.Route ?? weighing.Route,
                Ran = weighing.Ran || opinion.Ran,
                Findings = [.. weighing.Findings, .. opinion.Findings],
            };
            if (opinion.Verdict is { } verdict)
            {
                DiagnosisResult answer = new(verdict, weighing.Ran, opinion.NeverRan, weighing.Route, weighing.Findings, rule.Name);
                return _after.Aggregate(answer, (result, step) => step.Correct(input, result));
            }
        }

        throw new InvalidOperationException($"the ladder's last rule {last.Name} gave no verdict");
    }
}

/// <summary>Step 9.5's "else inconclusive": the ladder's last rule, so every input gets a verdict.</summary>
internal static class Inconclusive
{
    private static readonly VerdictKind _inconclusive = VerdictCatalogue.Get("feed.inconclusive-early");

    public static Rule Rule { get; } = new("inconclusive", _ => true, _ => Opinion.Says(Verdict.Of(_inconclusive)));
}
