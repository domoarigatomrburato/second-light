namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A value a reader read off a log, with the line it came from, so a finding can cite it.</summary>
/// <typeparam name="T">The value's type.</typeparam>
/// <param name="Value">What the line says.</param>
/// <param name="Line">The line it was read from.</param>
internal sealed record Fact<T>(T Value, LogLine Line);

/// <summary>
/// Whether a log describes the launch another log describes, by their clocks (diagnosis.md, "What must never happen"), with the two
/// lines it was timed by, so a finding can say why: a line that is null, or unstamped, leaves the logs untied.
/// </summary>
/// <param name="Tied">The clocks tie the logs; false without a clock on both sides.</param>
/// <param name="Ours">This log's line the tie is timed by, or null when it has none.</param>
/// <param name="Theirs">The other log's line, or null when it has none.</param>
internal sealed record Tie(bool Tied, LogLine? Ours, LogLine? Theirs)
{
    /// <summary>The tie of <paramref name="ours"/> to <paramref name="theirs"/>: ours within <paramref name="before"/> before to <paramref name="after"/> after theirs, across midnight.</summary>
    public static Tie Of(LogLine? ours, LogLine? theirs, TimeSpan before, TimeSpan after) =>
        new(ours?.Clock is { } mine && theirs?.Clock is { } other && LogClock.Tied(mine, other, before, after), ours, theirs);
}
