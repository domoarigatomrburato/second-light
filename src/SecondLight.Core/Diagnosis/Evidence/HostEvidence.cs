namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What the helper's last run says (diagnosis.md, "Every log and file the tool reads", the helper log's row): the run read as
/// <see cref="HostLog.Kinds"/>.
/// </summary>
/// <param name="Session">The run's lines, by kind.</param>
internal sealed record HostEvidence(SessionLines Session)
{
    /// <summary>How long before the feed's <c>host spawned</c> the helper's run may start and still be that launch's.</summary>
    public static readonly TimeSpan TieBefore = TimeSpan.FromSeconds(10);

    /// <summary>How long after the feed's <c>host spawned</c> the helper's run may start and still be that launch's.</summary>
    public static readonly TimeSpan TieAfter = TimeSpan.FromSeconds(180);

    /// <summary>The evidence in <paramref name="text"/>, the log's tail: the helper's last run read as <see cref="HostLog.Kinds"/>.</summary>
    public static HostEvidence Of(string text) => new(SessionLines.Of(HostLog.Session(text), HostLog.Kinds));

    /// <summary>
    /// Whether this run is the launch <paramref name="feed"/>'s last session describes (diagnosis.md, "What must never happen"): the
    /// run, timed by its banner, else by its first stamped <c>[host]</c> line (an excerpt may have dropped the banner), within
    /// <see cref="TieBefore"/> before to <see cref="TieAfter"/> after the feed's last <c>host spawned</c>, across midnight; not tied
    /// without a clock on both sides.
    /// </summary>
    public Tie TiedTo(FeedEvidence feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        LogLine? started = Session.First(HostLog.Banner) is { Clock: not null } banner ? banner : Session.Of(HostLog.Said).FirstOrDefault(said => said.Clock is not null);
        return Tie.Of(started, feed.Session.Last(FeedLog.HostSpawned), TieBefore, TieAfter);
    }
}
