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
        _ = kind.Text(arguments);
        return new(kind, arguments);
    }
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
        _ = kind.Text(arguments);
        return new(kind, level, line, arguments);
    }
}

/// <summary>The diagnosis's answer (diagnosis.md, "The answer").</summary>
/// <param name="Verdict">The headline.</param>
/// <param name="Ran">The logs show the game ran with this install.</param>
/// <param name="NeverRan">The verdict rests on there being no log: better proof the game ran must replace it.</param>
/// <param name="Route">Null when unknown.</param>
/// <param name="Findings">The evidence under the verdict, in order.</param>
/// <param name="Rule">The name of the rule that gave the verdict, so a test can ask which one fired.</param>
internal sealed record DiagnosisResult(Verdict Verdict, bool Ran, bool NeverRan, RouteId? Route, IReadOnlyList<Finding> Findings, string Rule);
