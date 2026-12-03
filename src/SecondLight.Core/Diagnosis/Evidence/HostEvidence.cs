namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// What the helper's last run says (diagnosis.md, "Every log and file the tool reads", the helper log's row), each list in the order
/// of the log.
/// </summary>
/// <param name="Blank">The run holds nothing but white space.</param>
/// <param name="Lines">Every line of the run read as the reader's kinds, in order.</param>
/// <param name="Banner">The banner the run starts with; empty when the tail holds none.</param>
/// <param name="FirstSaid">The run's first <c>[host]</c> line, or null.</param>
/// <param name="DeviceRemoved">Each <c>[host] Present failed 0x887A0005</c>, as the code.</param>
/// <param name="Outcomes">Each <c>[host] neural consumer outcome: ...</c>, as what follows.</param>
/// <param name="NeuralUplift">Each <c>NeuralUplift=0|1</c>, as whether it is on: the last counts.</param>
/// <param name="NgxInit">Each <c>[host] NVSDK_NGX_D3D12_Init -> 0x1 (Success)</c>.</param>
/// <param name="AddOnFile">Each <c>[host] DLSS 5 add-on file: &lt;file&gt;</c>, as the file.</param>
/// <param name="AddOnVersion">Each <c>[host] DLSS 5 add-on: v&lt;version&gt;</c>, as the version.</param>
/// <param name="GotRuntime">Lines only a runtime that reached the add-on writes.</param>
/// <param name="Decisive">The decisive lines.</param>
internal sealed record HostEvidence(
    bool Blank,
    IReadOnlyList<LogLine> Lines,
    IReadOnlyList<LogLine> Banner,
    LogLine? FirstSaid,
    IReadOnlyList<Fact<string>> DeviceRemoved,
    IReadOnlyList<Fact<string>> Outcomes,
    IReadOnlyList<Fact<bool>> NeuralUplift,
    IReadOnlyList<LogLine> NgxInit,
    IReadOnlyList<Fact<string>> AddOnFile,
    IReadOnlyList<Fact<string>> AddOnVersion,
    IReadOnlyList<LogLine> GotRuntime,
    DecisiveEvidence Decisive)
{
    /// <summary>How long before the feed's <c>host spawned</c> the helper's run may start and still be that launch's.</summary>
    public static readonly TimeSpan TieBefore = TimeSpan.FromSeconds(10);

    /// <summary>How long after the feed's <c>host spawned</c> the helper's run may start and still be that launch's.</summary>
    public static readonly TimeSpan TieAfter = TimeSpan.FromSeconds(180);

    /// <summary>The evidence in <paramref name="text"/>, the log's tail: the helper's last run read as <see cref="HostLog.Kinds"/>.</summary>
    public static HostEvidence Of(string text)
    {
        string session = HostLog.Session(text);
        LogLine[] lines = [.. LogLines.Of(session, HostLog.Kinds)];
        return new HostEvidence(
            string.IsNullOrWhiteSpace(session),
            lines,
            FeedEvidence.Of(lines, HostLog.Banner),
            FeedEvidence.Of(lines, HostLog.Said).FirstOrDefault(),
            Group(lines, HostLog.DeviceRemoved, "code"),
            Group(lines, HostLog.ConsumerOutcome, "said"),
            [.. FeedEvidence.Of(lines, HostLog.NeuralUplift).Select(line => new Fact<bool>(line.Match.Groups["on"].Value != "0", line))],
            FeedEvidence.Of(lines, HostLog.NgxInit),
            Group(lines, HostLog.AddOnFile, "file"),
            Group(lines, HostLog.AddOnVersion, "version"),
            FeedEvidence.Of(lines, HostLog.GotRuntime),
            DecisiveEvidence.Of(lines));
    }

    /// <summary>
    /// Whether this run is the launch <paramref name="feed"/>'s last session describes (diagnosis.md, "What must never happen"): its
    /// first line, after a banner, within <see cref="TieBefore"/> before to <see cref="TieAfter"/> after the feed's last
    /// <c>host spawned</c>, across midnight. Null when either clock is missing: the logs' clocks cannot tell.
    /// </summary>
    public bool? TiedTo(FeedEvidence feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        TimeSpan? spawned = feed.HostSpawned.Count > 0 ? feed.HostSpawned[^1].Clock : null;
        TimeSpan? started = Banner.Count > 0 ? FirstSaid?.Clock : null;
        return spawned is { } spawn && started is { } start ? LogClock.Tied(start, spawn, TieBefore, TieAfter) : null;
    }

    private static Fact<string>[] Group(LogLine[] lines, LineKind kind, string group) =>
        [.. FeedEvidence.Of(lines, kind).Select(line => new Fact<string>(line.Match.Groups[group].Value.Trim(), line))];
}
