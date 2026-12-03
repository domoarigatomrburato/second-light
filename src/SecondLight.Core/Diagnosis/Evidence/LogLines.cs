namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log's text read line by line as the kinds a reader declares.</summary>
internal static class LogLines
{
    /// <summary>
    /// Each line of <paramref name="text"/> in order, once for each of <paramref name="kinds"/> its pattern matches, stamped with
    /// the line's own clock (<see cref="LogClock.Stamp"/>).
    /// </summary>
    public static IEnumerable<LogLine> Of(string text, IReadOnlyList<LineKind> kinds) =>
        text.Split('\n').SelectMany(raw =>
        {
            string line = raw.TrimEnd('\r');
            return kinds.Where(kind => kind.Pattern.IsMatch(line)).Select(kind => new LogLine(kind, line, LogClock.Stamp(line)));
        });
}
