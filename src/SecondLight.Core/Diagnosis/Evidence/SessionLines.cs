namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The lines of a log's last session read as a reader's kinds, in order, with where each stands among the session's lines: a rule
/// that asks what came last (the closing-fault exemption, "a few lines of teardown") reads it here rather than in the text.
/// </summary>
internal sealed class SessionLines
{
    private readonly Dictionary<LogLine, int> _positions;

    private SessionLines(IReadOnlyList<LogLine> lines, Dictionary<LogLine, int> positions, int count)
    {
        Lines = lines;
        _positions = positions;
        Count = count;
    }

    /// <summary>Every line of the session read as a kind, in order; a line read as two kinds is here twice.</summary>
    public IReadOnlyList<LogLine> Lines { get; }

    /// <summary>How many lines of the session hold more than white space.</summary>
    public int Count { get; }

    /// <summary>The lines of <paramref name="session"/> read as <paramref name="kinds"/>.</summary>
    public static SessionLines Of(string session, IReadOnlyList<LineKind> kinds)
    {
        List<LogLine> lines = [];
        Dictionary<LogLine, int> positions = [with(ReferenceEqualityComparer.Instance)];
        int count = 0;
        foreach (string line in session.Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)))
        {
            foreach (LogLine read in LogLines.Of(line, kinds))
            {
                lines.Add(read);
                positions[read] = count;
            }

            count++;
        }

        return new(lines, positions, count);
    }

    /// <summary>The lines read as <paramref name="kind"/>, in order.</summary>
    public IEnumerable<LogLine> Of(LineKind kind) => Lines.Where(line => line.Kind == kind);

    /// <summary>The last line read as <paramref name="kind"/>; null when there is none.</summary>
    public LogLine? Last(LineKind kind) => Lines.LastOrDefault(line => line.Kind == kind);

    /// <summary>Whether any line was read as <paramref name="kind"/>.</summary>
    public bool Has(LineKind kind) => Lines.Any(line => line.Kind == kind);

    /// <summary>How many of the session's lines holding more than white space come after <paramref name="line"/>, one of <see cref="Lines"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="line"/> is not one of <see cref="Lines"/>.</exception>
    public int After(LogLine line) =>
        _positions.TryGetValue(line, out int position) ? Count - position - 1 : throw new ArgumentException("not a line of this session", nameof(line));
}
