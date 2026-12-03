using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Diagnosis.Rules;

internal enum FindingLevel
{
    Ok,
    Warn,
    Bad,
    Info,
}

/// <summary>A verdict and the values its text names (a module, a name, a count), never an English fragment.</summary>
internal sealed record Verdict
{
    private Verdict(VerdictKind kind, IReadOnlyList<object> arguments)
    {
        Kind = kind;
        Arguments = arguments;
    }

    public VerdictKind Kind { get; }

    public IReadOnlyList<object> Arguments { get; }

    /// <exception cref="ArgumentException">The kind's text takes another count of values: refused here, not when it is shown.</exception>
    public static Verdict Of(VerdictKind kind, params object[] arguments)
    {
        ArgumentNullException.ThrowIfNull(kind);
        CatalogueText.Check(kind.TextId, arguments);
        return new(kind, arguments);
    }

    // The same verdict rebuilt is the same verdict: a correction that keeps it must not take the rule's name.
    public bool Equals(Verdict? other) => other is not null && ReferenceEquals(Kind, other.Kind) && Arguments.SequenceEqual(other.Arguments);

    public override int GetHashCode() => Arguments.Aggregate(Kind.GetHashCode(), HashCode.Combine);
}

/// <summary>A finding under the verdict, with the values its text names and the log line it rests on, when it rests on one.</summary>
internal sealed record Finding
{
    private Finding(FindingKind kind, FindingLevel level, LogLine? line, IReadOnlyList<object> arguments)
    {
        Kind = kind;
        Level = level;
        Line = line;
        Arguments = arguments;
    }

    public FindingKind Kind { get; }

    public FindingLevel Level { get; }

    public LogLine? Line { get; }

    public IReadOnlyList<object> Arguments { get; }

    /// <exception cref="ArgumentException">The kind's text takes another count of values: refused here, not when it is shown.</exception>
    public static Finding Of(FindingKind kind, FindingLevel level, LogLine? line, params object[] arguments)
    {
        ArgumentNullException.ThrowIfNull(kind);
        CatalogueText.Check(kind.TextId, arguments);
        return new(kind, level, line, arguments);
    }
}

/// <summary>
/// The diagnosis's answer (diagnosis.md, "The answer"). <see cref="NeverRan"/> says the verdict rests on there being no log, so
/// better proof the game ran must replace it; the route is null when unknown; <see cref="Rule"/> names the rule that gave the
/// verdict, so a test can ask which one fired.
/// </summary>
internal sealed record DiagnosisResult(Verdict Verdict, bool Ran, bool NeverRan, RouteId? Route, IReadOnlyList<Finding> Findings, string Rule);
