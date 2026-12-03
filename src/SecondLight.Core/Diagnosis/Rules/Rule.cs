using SecondLight.Core.Routes;

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>Where the ladder stands when a rule is asked: the input, and what the rules above it settled and added.</summary>
internal sealed record Weighing(DiagnosisInput Input, RouteId? Route, bool Ran, IReadOnlyList<Finding> Findings)
{
    public static Weighing Start(DiagnosisInput input) => new(input, null, false, []);
}

/// <summary>
/// What a rule answers: a verdict, or only findings to add (the spec's "adds a finding" steps). A null route leaves it as the
/// rules above settled it.
/// </summary>
internal sealed record Opinion(Verdict? Verdict, IReadOnlyList<Finding> Findings, bool Ran = false, bool NeverRan = false, RouteId? Route = null)
{
    public static Opinion Says(Verdict verdict, params Finding[] findings) => new(verdict, findings);

    public static Opinion Adds(params Finding[] findings) => new(null, findings);
}

/// <summary>
/// One step of the ladder (diagnosis.md, "The order evidence is weighed in"), named so a test can ask which rule fired. Replaces
/// the reference's 236-branch chain, where order was the only structure. A null opinion is no opinion: the precondition and the
/// answer are one function, so what the precondition matched reaches the verdict.
/// </summary>
internal sealed class Rule(string name, Func<Weighing, Opinion?> weigh)
{
    public string Name { get; } = name;

    public Opinion? Weigh(Weighing weighing) => weigh(weighing);
}

/// <summary>
/// A step after the ladder: the post-pass (step 11) or a caller's correction (step 12). Returning the answer it was given leaves
/// it; an answer with another verdict names this step as the rule.
/// </summary>
internal sealed class Correction(string name, Func<DiagnosisInput, DiagnosisResult, DiagnosisResult> correct)
{
    public string Name { get; } = name;

    public DiagnosisResult Correct(DiagnosisInput input, DiagnosisResult result) =>
        correct(input, result) is var corrected && corrected.Verdict != result.Verdict ? corrected with { Rule = Name } : corrected;
}
