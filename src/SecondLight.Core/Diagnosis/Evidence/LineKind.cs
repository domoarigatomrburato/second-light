using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>Which lines of a kind a report's excerpt keeps.</summary>
internal enum KeepRule
{
    /// <summary>The newest lines of the kind.</summary>
    Newest,

    /// <summary>The first line of the kind.</summary>
    First,

    /// <summary>The first line of the kind and its newest lines.</summary>
    FirstAndNewest,

    /// <summary>The first line of the kind with a clock.</summary>
    FirstStamped,

    /// <summary>A line of the kind and the lines after it, as one block.</summary>
    Block,

    /// <summary>Every line of the kind: a rule weighs them all; the excerpt's budget, not the kind, bounds them.</summary>
    All,
}

/// <summary>
/// What a report's excerpt keeps of a kind (diagnosis.md, "Excerpts are built so a replay reaches the same verdict"): the reader that
/// reads the kind says which of its lines a rule weighs, so the excerpt keeps them.
/// </summary>
/// <param name="Rule">Which lines.</param>
/// <param name="Lines">How many: the newest <c>n</c>, or a block's lines after its marker; <see cref="int.MaxValue"/> for every line.</param>
internal sealed record LineKeep(KeepRule Rule, int Lines)
{
    /// <summary>The newest line, which a rule reading the last of the kind weighs: the default.</summary>
    public static LineKeep Newest { get; } = new(KeepRule.Newest, 1);

    /// <summary>The first line.</summary>
    public static LineKeep First { get; } = new(KeepRule.First, 1);


    /// <summary>The first line with a clock, which times the run when its first line has none.</summary>
    public static LineKeep FirstStamped { get; } = new(KeepRule.FirstStamped, 1);

    /// <summary>Every line, for a kind whose lines a rule weighs all of (every add-on registered, every shader that failed).</summary>
    public static LineKeep All { get; } = new(KeepRule.All, int.MaxValue);

    /// <summary>The first line and the newest <paramref name="lines"/>: <c>FirstAndNewest(1)</c> is the first and the last.</summary>
    public static LineKeep FirstAndNewest(int lines) => new(KeepRule.FirstAndNewest, lines);

    /// <summary>The newest <paramref name="lines"/> lines.</summary>
    public static LineKeep Last(int lines) => new(KeepRule.Newest, lines);

    /// <summary>The marker line and the <paramref name="lines"/> lines after it.</summary>
    public static LineKeep Block(int lines) => new(KeepRule.Block, lines);
}

/// <summary>
/// Words every line of some kinds holds, so a line without them is not matched against those kinds' patterns: checked once per
/// line, ignoring case.
/// </summary>
/// <param name="words">The words; a line holding any of them opens the gate.</param>
internal sealed class LineGate(params string[] words)
{
    /// <summary>Whether <paramref name="line"/> holds one of the words.</summary>
    public bool Opens(string line) => words.Any(word => line.Contains(word, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A kind of log line a reader reads: a rule of the diagnosis reads a line only as one of these, so the report keeps every line a
/// rule can have read. Its name is the reader's name, a dot and words joined by '-' (<c>feed.frame-delivered</c>); a reader declares
/// its kinds as static fields built with <see cref="Of"/> and lists them in one static list, and <see cref="LineKinds.All"/> joins the
/// readers' lists. Kinds are compared by identity.
/// </summary>
internal class LineKind
{
    private protected LineKind(string reader, string local, Regex pattern, LineKeep? keep, LineGate? gate)
    {
        Reader = reader;
        Local = local;
        Pattern = pattern;
        Keep = keep ?? LineKeep.Newest;
        Gate = gate;
    }

    /// <summary>The reader the kind belongs to (<c>feed</c>).</summary>
    public string Reader { get; }

    /// <summary>The kind's name within its reader (<c>frame-delivered</c>).</summary>
    public string Local { get; }

    /// <summary>What one line, without its line break, must match; a <c>[GeneratedRegex]</c> of the reader.</summary>
    public Regex Pattern { get; }

    /// <summary>Which of its lines a report's excerpt keeps.</summary>
    public LineKeep Keep { get; }

    /// <summary>Words a line must hold before the pattern is tried, or null.</summary>
    public LineGate? Gate { get; }

    /// <summary>The kind's stable name, unique across the readers: <c>reader.local</c>.</summary>
    public string Name => $"{Reader}.{Local}";

    /// <summary>A kind of <paramref name="reader"/> that says something by being there.</summary>
    public static LineKind Of(string reader, string local, Regex pattern, LineKeep? keep = null, LineGate? gate = null) => new(reader, local, pattern, keep, gate);

    /// <summary>A kind of <paramref name="reader"/> whose lines each carry a value, read off a line by <paramref name="value"/>.</summary>
    public static LineKind<T> Of<T>(string reader, string local, Regex pattern, Func<LogLine, T> value, LineKeep? keep = null, LineGate? gate = null) =>
        new(reader, local, pattern, value, keep, gate);

    public override string ToString() => Name;
}

/// <summary>A <see cref="LineKind"/> whose lines each carry a value, a <see cref="Fact{T}"/>.</summary>
/// <typeparam name="T">The value's type.</typeparam>
internal sealed class LineKind<T> : LineKind
{
    private readonly Func<LogLine, T> _value;

    internal LineKind(string reader, string local, Regex pattern, Func<LogLine, T> value, LineKeep? keep, LineGate? gate)
        : base(reader, local, pattern, keep, gate) => _value = value;

    /// <summary>The value <paramref name="line"/>, a line of this kind, carries.</summary>
    public Fact<T> Fact(LogLine line) => new(_value(line), line);
}
