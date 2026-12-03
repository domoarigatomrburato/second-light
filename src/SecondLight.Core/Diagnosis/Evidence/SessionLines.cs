namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// A log's last session read as a reader's kinds, in one pass: every line read as a kind, in order, looked up by kind, with where each
/// stands among the session's lines. A rule that asks what came last (the closing-fault exemption, "a few lines of teardown") reads it
/// here rather than in the text.
/// </summary>
internal sealed class SessionLines
{
    private readonly Dictionary<LineKind, LogLine[]> _byKind;

    // For each line of the session, how many lines holding more than white space come after it; and where it starts in the session.
    private readonly int[] _after;
    private readonly int[] _starts;

    private SessionLines(IReadOnlyList<LogLine> lines, int[] after, int[] starts, int count)
    {
        Lines = lines;
        _after = after;
        _starts = starts;
        Count = count;
        _byKind = lines.GroupBy(line => line.Kind).ToDictionary(group => group.Key, group => group.ToArray());
    }

    /// <summary>A session with no lines: no log, or nothing in it.</summary>
    public static SessionLines Empty { get; } = Of(string.Empty, []);

    /// <summary>Every line of the session read as a kind, in order; a line read as two kinds is here twice.</summary>
    public IReadOnlyList<LogLine> Lines { get; }

    /// <summary>How many lines of the session hold more than white space: 0 for a log with nothing in it.</summary>
    public int Count { get; }

    /// <summary>
    /// The lines of <paramref name="session"/> read as <paramref name="kinds"/>, each stamped with the line's clock
    /// (<see cref="LogClock.Stamp"/>, parsed once per line), a kind's gate checked once per line before its pattern.
    /// </summary>
    public static SessionLines Of(string session, IReadOnlyList<LineKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(kinds);
        string[] raw = session.Split('\n');
        List<LogLine> lines = [];
        int[] starts = new int[raw.Length];
        Dictionary<LineGate, bool> open = [with(ReferenceEqualityComparer.Instance)];
        for (int number = 0, start = 0; number < raw.Length; start += raw[number].Length + 1, number++)
        {
            starts[number] = start;
            string line = raw[number].TrimEnd('\r');
            if (!string.IsNullOrWhiteSpace(line))
            {
                open.Clear();
                Read(line, number, kinds, open, lines);
            }
        }

        int[] after = new int[raw.Length];
        int count = 0;
        for (int number = raw.Length - 1; number >= 0; number--)
        {
            after[number] = count;
            count += string.IsNullOrWhiteSpace(raw[number]) ? 0 : 1;
        }

        return new SessionLines(lines, after, starts, count);
    }

    /// <summary>The lines read as <paramref name="kind"/>, in order.</summary>
    public IReadOnlyList<LogLine> Of(LineKind kind) => _byKind.TryGetValue(kind, out LogLine[]? lines) ? lines : [];

    /// <summary>Whether any line was read as <paramref name="kind"/>.</summary>
    public bool Has(LineKind kind) => _byKind.ContainsKey(kind);

    /// <summary>The first line read as <paramref name="kind"/>; null when there is none.</summary>
    public LogLine? First(LineKind kind) => _byKind.TryGetValue(kind, out LogLine[]? lines) ? lines[0] : null;

    /// <summary>The last line read as <paramref name="kind"/>; null when there is none.</summary>
    public LogLine? Last(LineKind kind) => _byKind.TryGetValue(kind, out LogLine[]? lines) ? lines[^1] : null;

    /// <summary>The value each line read as <paramref name="kind"/> carries, in order.</summary>
    public IReadOnlyList<Fact<T>> Facts<T>(LineKind<T> kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return [.. Of(kind).Select(kind.Fact)];
    }

    /// <summary>The value the first line read as <paramref name="kind"/> carries; null when there is none.</summary>
    public Fact<T>? First<T>(LineKind<T> kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return First((LineKind)kind) is { } line ? kind.Fact(line) : null;
    }

    /// <summary>The value the last line read as <paramref name="kind"/> carries; null when there is none.</summary>
    public Fact<T>? Last<T>(LineKind<T> kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return Last((LineKind)kind) is { } line ? kind.Fact(line) : null;
    }

    /// <summary>How many of the session's lines holding more than white space come after <paramref name="line"/>, a line of this session.</summary>
    /// <exception cref="ArgumentException"><paramref name="line"/>'s number is not a line of this session.</exception>
    public int After(LogLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Number >= 0 && line.Number < _after.Length ? _after[line.Number] : throw new ArgumentException("not a line of this session", nameof(line));
    }

    /// <summary>Where <paramref name="line"/>, a line of this session, starts in the session's text.</summary>
    /// <exception cref="ArgumentException"><paramref name="line"/>'s number is not a line of this session.</exception>
    public int Offset(LogLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Number >= 0 && line.Number < _starts.Length ? _starts[line.Number] : throw new ArgumentException("not a line of this session", nameof(line));
    }

    private static void Read(string line, int number, IReadOnlyList<LineKind> kinds, Dictionary<LineGate, bool> open, List<LogLine> lines)
    {
        TimeSpan? clock = null;
        bool stamped = false;
        foreach (LineKind kind in kinds)
        {
            if (kind.Gate is { } gate && !Opens(gate, line, open))
            {
                continue;
            }

            System.Text.RegularExpressions.Match match = kind.Pattern.Match(line);
            if (match.Success)
            {
                if (!stamped)
                {
                    clock = LogClock.Stamp(line);
                    stamped = true;
                }

                lines.Add(new LogLine(kind, line, clock, number, match));
            }
        }
    }

    private static bool Opens(LineGate gate, string line, Dictionary<LineGate, bool> open)
    {
        if (!open.TryGetValue(gate, out bool opens))
        {
            opens = gate.Opens(line);
            open[gate] = opens;
        }

        return opens;
    }
}
