using SecondLight.Core.Routes;

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>Where the ladder stands when a rule is asked: the input, and what the rules above it settled and added.</summary>
internal sealed record Weighing(DiagnosisInput Input, RouteId? Route, bool Ran, IReadOnlyList<Finding> Findings);

/// <summary>
/// What a rule answers when its precondition holds: a verdict, or only findings to add (the spec's "adds a finding" steps). A null
/// route leaves it as the rules above settled it.
/// </summary>
internal sealed record Opinion(Verdict? Verdict, IReadOnlyList<Finding> Findings, bool Ran = false, bool NeverRan = false, RouteId? Route = null)
{
    public static Opinion Says(Verdict verdict, params Finding[] findings) => new(verdict, findings);

    public static Opinion Adds(params Finding[] findings) => new(null, findings);
}

/// <summary>
/// One step of the ladder (diagnosis.md, "The order evidence is weighed in"), named so a test can ask which rule fired. Replaces
/// the reference's 236-branch chain, where order was the only structure.
/// </summary>
internal sealed class Rule(string name, Func<Weighing, bool> applies, Func<Weighing, Opinion> weigh)
{
    public string Name { get; } = name;

    /// <summary>Null when the precondition does not hold: no opinion.</summary>
    public Opinion? Weigh(Weighing weighing) => applies(weighing) ? weigh(weighing) : null;
}

/// <summary>
/// A step after the ladder: the post-pass (step 11) or a caller's correction (step 12). It rewrites the answer, or leaves it
/// (null); the answer it gives names it as the rule unless it kept the verdict.
/// </summary>
internal sealed class Correction(string name, Func<DiagnosisInput, DiagnosisResult, DiagnosisResult?> correct)
{
    public string Name { get; } = name;

    public DiagnosisResult Correct(DiagnosisInput input, DiagnosisResult result) =>
        correct(input, result) is { } corrected
            ? corrected.Verdict == result.Verdict ? corrected with { Rule = result.Rule } : corrected with { Rule = Name }
            : result;
}
