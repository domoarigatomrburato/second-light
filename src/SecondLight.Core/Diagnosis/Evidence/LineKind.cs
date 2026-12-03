using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// A kind of log line a reader reads: a rule of the diagnosis reads a line only as one of these, so the report keeps every line a
/// rule can have read. Its name is the reader's name, a dot and words joined by '-' (<c>feed.frame-delivered</c>); a reader lists
/// its kinds in one static list, and <see cref="LineKinds.All"/> joins the readers' lists.
/// </summary>
/// <param name="Name">The kind's stable name, unique across the readers.</param>
/// <param name="Reader">The reader the kind belongs to (<c>feed</c>); the name starts with it.</param>
/// <param name="Pattern">What one line, without its line break, must match; a <c>[GeneratedRegex]</c> of the reader.</param>
internal sealed record LineKind(string Name, string Reader, Regex Pattern)
{
    /// <summary>Every line of <paramref name="text"/> that is this kind, in order.</summary>
    public IEnumerable<LogLine> In(string text) => LogLines.Of(text, [this]);
}
