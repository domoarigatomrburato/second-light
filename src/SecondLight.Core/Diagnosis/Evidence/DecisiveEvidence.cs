namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The decisive lines (<see cref="DecisiveKinds"/>) of the feed log, the helper's log and ReShade.log joined in that order, the
/// order step 9 weighs them in (the reference joins the three texts, chain.py:1785): the first match wins.
/// </summary>
internal sealed class DecisiveEvidence
{
    private readonly (SessionLines Session, DecisiveKinds Kinds)[] _logs;

    private DecisiveEvidence((SessionLines Session, DecisiveKinds Kinds)[] logs) => _logs = logs;

    /// <summary>The highest frame number delivered or evaluated, 0 with none.</summary>
    public long MostFrames => Facts(kinds => kinds.FrameDelivered).Select(frame => frame.Value).DefaultIfEmpty(0).Max();

    /// <summary>
    /// The three logs' decisive lines, in step 9's order; a log that is null (not read, or not this launch's, as the helper's log
    /// when it is not tied) adds none.
    /// </summary>
    public static DecisiveEvidence Join(FeedEvidence? feed, HostEvidence? host, ReshadeEvidence? reshade) =>
        new([
            .. new (SessionLines? Session, DecisiveKinds Kinds)[] { (feed?.Session, FeedLog.Decisive), (host?.Session, HostLog.Decisive), (reshade?.Session, ReshadeLog.Decisive) }
                .Where(log => log.Session is not null)
                .Select(log => (log.Session!, log.Kinds)),
        ]);

    /// <summary>The lines read as the decisive kind <paramref name="kind"/> picks, in step 9's order.</summary>
    public IReadOnlyList<LogLine> Of(Func<DecisiveKinds, LineKind> kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return [.. _logs.SelectMany(log => log.Session.Of(kind(log.Kinds)))];
    }

    /// <summary>The values of the lines read as the decisive kind <paramref name="kind"/> picks, in step 9's order.</summary>
    public IReadOnlyList<Fact<T>> Facts<T>(Func<DecisiveKinds, LineKind<T>> kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return [.. _logs.SelectMany(log => log.Session.Facts(kind(log.Kinds)))];
    }

    /// <summary>The first line read as the decisive kind <paramref name="kind"/> picks, in step 9's order; null with none.</summary>
    public LogLine? First(Func<DecisiveKinds, LineKind> kind) => Of(kind) is [var first, ..] ? first : null;

    /// <summary>The first value of the decisive kind <paramref name="kind"/> picks, in step 9's order; null with none.</summary>
    public Fact<T>? First<T>(Func<DecisiveKinds, LineKind<T>> kind) => Facts(kind) is [var first, ..] ? first : null;
}
