using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A line of a log read as a <see cref="LineKind"/>: the evidence a fact came from, which a finding cites and a report keeps.</summary>
/// <param name="Kind">What the line was read as.</param>
/// <param name="Text">The line as written, without its line break.</param>
/// <param name="Clock">The time of day the line is stamped with, or null when it has no stamp.</param>
internal sealed record LogLine(LineKind Kind, string Text, TimeSpan? Clock)
{
    /// <summary>The match of the kind's pattern in the line, to read its groups from.</summary>
    public Match Match => Kind.Pattern.Match(Text);
}
