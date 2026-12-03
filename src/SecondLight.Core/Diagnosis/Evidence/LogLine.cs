using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A line of a log read as a <see cref="LineKind"/>: the evidence a fact came from, which a finding cites and a report keeps.</summary>
internal sealed record LogLine
{
    /// <summary>A line read as <paramref name="kind"/>, with the match its pattern made (matched here when not given), kept so the line is matched once.</summary>
    /// <param name="kind">What the line was read as.</param>
    /// <param name="text">The line as written, without its line break.</param>
    /// <param name="clock">The time of day the line is stamped with, or null when it has no stamp.</param>
    /// <param name="number">The line's number in its session, from 0, blank lines counted.</param>
    /// <param name="match">The kind's pattern's match in the line, or null to match it here.</param>
    public LogLine(LineKind kind, string text, TimeSpan? clock, int number, Match? match = null)
    {
        ArgumentNullException.ThrowIfNull(kind);
        Kind = kind;
        Text = text;
        Clock = clock;
        Number = number;
        Match = match ?? kind.Pattern.Match(text);
    }

    public LineKind Kind { get; }

    public string Text { get; }

    public TimeSpan? Clock { get; }

    public int Number { get; }

    /// <summary>The match of the kind's pattern in the line, to read its groups from.</summary>
    public Match Match { get; }

    /// <summary>The group <paramref name="name"/> of <see cref="Match"/>; null when it did not take part in the match.</summary>
    public string? Group(string name) => Match.Groups[name] is { Success: true } group ? group.Value : null;

    /// <summary>The group <paramref name="name"/> of <see cref="Match"/>; empty when it did not take part in the match.</summary>
    public string GroupText(string name) => Group(name) ?? string.Empty;

    public string GroupTrimmed(string name) => GroupText(name).Trim();

    // The match is how the line was read, not what it is: it stays out of equality.
    public bool Equals(LogLine? other) => other is not null && Kind == other.Kind && Text == other.Text && Clock == other.Clock && Number == other.Number;

    public override int GetHashCode() => HashCode.Combine(Kind, Text, Clock, Number);
}
