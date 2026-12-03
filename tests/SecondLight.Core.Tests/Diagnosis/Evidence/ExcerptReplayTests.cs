using System.Collections;
using System.Reflection;
using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>
/// A report's excerpt keeps each kind's lines its keep policy names, so a replay reaches the same verdict (diagnosis.md, "Excerpts are
/// built so a replay reaches the same verdict"): over the corpus, every reader's evidence built from only the kept lines equals the
/// evidence built from the whole session. The dropped lines are blanked in place, so the kept ones keep their numbers and offsets.
/// </summary>
[TestClass]
public sealed class ExcerptReplayTests
{
    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Reshade), typeof(EvidenceLogs))]
    public void ReShade_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "reshade"), ReshadeLog.Session, ReshadeEvidence.Of, evidence => evidence.Session, ReshadeLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Feed), typeof(EvidenceLogs))]
    public void The_feed_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "feed"), FeedLog.Session, FeedEvidence.Of, evidence => evidence.Session, FeedLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Host), typeof(EvidenceLogs))]
    public void The_helper_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "host"), HostLog.Session, HostEvidence.Of, evidence => evidence.Session, HostLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Bridge), typeof(EvidenceLogs))]
    public void The_bridge_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "bridge"), text => BridgeLog.Session(text) ?? string.Empty, BridgeEvidence.Of, evidence => evidence.Session, BridgeLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Opti), typeof(EvidenceLogs))]
    public void OptiScaler_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "opti"), OptiScalerLog.LastRun, OptiScalerLog.Evidence, lines => lines, OptiScalerLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Standalone), typeof(EvidenceLogs))]
    public void The_standalone_add_on_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "standalone"), StandaloneLog.Session, StandaloneLog.Evidence, lines => lines, StandaloneLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Remix), typeof(EvidenceLogs))]
    public void Remix_s_evidence_survives_its_excerpt(string id) =>
        Same(EvidenceLogs.Text(id, "remix"), text => text, RemixLog.Evidence, lines => lines, RemixLog.Kinds);

    [TestMethod]
    [DynamicData(nameof(HostAndFeed))]
    public void The_helper_s_tie_to_the_feed_survives_both_excerpts(string id) => SameTie(EvidenceLogs.Text(id, "host"), EvidenceLogs.Text(id, "feed"));

    [TestMethod]
    public void Without_its_banner_the_helper_s_first_stamped_line_is_kept_to_time_the_tie() =>
        SameTie("cut-off [host] a line that lost its clock\n10:00:01.000  [host] frame 1 evaluated\n10:00:02.000  [host] frame 2 evaluated", "10:00:00.000  [feed32] host spawned (pid 1)");

    [TestMethod]
    [DynamicData(nameof(BridgeAndReshade))]
    public void The_bridge_s_tie_to_reshade_survives_both_excerpts(string id)
    {
        var bridge = BridgeEvidence.Of(EvidenceLogs.Text(id, "bridge"));
        var reshade = ReshadeEvidence.Of(EvidenceLogs.Text(id, "reshade"));

        Tie whole = bridge.TiedTo(reshade);
        Tie kept = BridgeEvidence.Of(Excerpt(BridgeLog.Session(EvidenceLogs.Text(id, "bridge")) ?? string.Empty, bridge.Session, BridgeLog.Kinds))
            .TiedTo(ReshadeEvidence.Of(Excerpt(ReshadeLog.Session(EvidenceLogs.Text(id, "reshade")), reshade.Session, ReshadeLog.Kinds)));

        Assert.AreEqual(Dump(whole), Dump(kept));
    }

    [TestMethod]
    [DynamicData(nameof(Decisive))]
    public void The_decisive_lines_step_9_weighs_survive_the_excerpts(string id)
    {
        string? feed = EvidenceLogs.Has(id, "feed") ? EvidenceLogs.Text(id, "feed") : null;
        string? host = EvidenceLogs.Has(id, "host") ? EvidenceLogs.Text(id, "host") : null;
        string? reshade = EvidenceLogs.Has(id, "reshade") ? EvidenceLogs.Text(id, "reshade") : null;
        var whole = DecisiveEvidence.Join(
            feed is null ? null : FeedEvidence.Of(feed), host is null ? null : HostEvidence.Of(host), reshade is null ? null : ReshadeEvidence.Of(reshade));
        var kept = DecisiveEvidence.Join(
            feed is null ? null : FeedEvidence.Of(Excerpt(FeedLog.Session(feed), FeedEvidence.Of(feed).Session, FeedLog.Kinds)),
            host is null ? null : HostEvidence.Of(Excerpt(HostLog.Session(host), HostEvidence.Of(host).Session, HostLog.Kinds)),
            reshade is null ? null : ReshadeEvidence.Of(Excerpt(ReshadeLog.Session(reshade), ReshadeEvidence.Of(reshade).Session, ReshadeLog.Kinds)));

        Assert.AreEqual(Weighed(whole), Weighed(kept));
    }

    public static IEnumerable<object[]> Decisive => EvidenceLogs.Feed.UnionBy(EvidenceLogs.Host, row => row[0]).UnionBy(EvidenceLogs.Reshade, row => row[0]);

    public static IEnumerable<object[]> HostAndFeed => EvidenceLogs.Host.IntersectBy(EvidenceLogs.Feed.Select(row => row[0]), row => row[0]);

    public static IEnumerable<object[]> BridgeAndReshade => EvidenceLogs.Bridge.IntersectBy(EvidenceLogs.Reshade.Select(row => row[0]), row => row[0]);

    /// <summary>The lines of <paramref name="lines"/> the keep policies of <paramref name="kinds"/> name, by their numbers.</summary>
    internal static SortedSet<int> Kept(SessionLines lines, IReadOnlyList<LineKind> kinds)
    {
        SortedSet<int> kept = [];
        foreach (LineKind kind in kinds)
        {
            IReadOnlyList<LogLine> of = lines.Of(kind);
            if (of.Count == 0)
            {
                continue;
            }

            kept.UnionWith(kind.Keep.Rule switch
            {
                KeepRule.Newest => of.TakeLast(kind.Keep.Lines).Select(line => line.Number),
                KeepRule.First => of.Take(kind.Keep.Lines).Select(line => line.Number),
                KeepRule.FirstAndNewest => of.TakeLast(kind.Keep.Lines).Select(line => line.Number).Prepend(of[0].Number),
                KeepRule.FirstStamped => of.Where(line => line.Clock is not null).Take(1).Select(line => line.Number),
                KeepRule.Block => of.SelectMany(line => Enumerable.Range(line.Number, kind.Keep.Lines + 1)),
                _ => of.Select(line => line.Number),
            });
        }

        return kept;
    }

    // The helper's tie to the feed is the same with both logs cut to their excerpts.
    private static void SameTie(string hostText, string feedText)
    {
        var host = HostEvidence.Of(hostText);
        var feed = FeedEvidence.Of(feedText);

        Tie whole = host.TiedTo(feed);
        Tie kept = HostEvidence.Of(Excerpt(HostLog.Session(hostText), host.Session, HostLog.Kinds)).TiedTo(FeedEvidence.Of(Excerpt(FeedLog.Session(feedText), feed.Session, FeedLog.Kinds)));

        Assert.IsNotNull(whole.Ours);
        Assert.AreEqual(Dump(whole), Dump(kept));
    }

    // The evidence built from the excerpt of the session equals the evidence built from the whole session.
    private static void Same<T>(string text, Func<string, string> session, Func<string, T> build, Func<T, SessionLines> linesOf, IReadOnlyList<LineKind> kinds)
        where T : notnull
    {
        string whole = session(text);
        T full = build(whole);
        T kept = build(Excerpt(whole, linesOf(full), kinds));

        Assert.AreEqual(Project(full, linesOf(full), kinds), Project(kept, linesOf(kept), kinds));
    }

    // The session with every line the policies do not keep blanked to spaces of its length.
    private static string Excerpt(string session, SessionLines lines, IReadOnlyList<LineKind> kinds)
    {
        SortedSet<int> kept = Kept(lines, kinds);
        return string.Join('\n', session.Split('\n').Select((line, number) => kept.Contains(number) ? line : new string(' ', line.Length)));
    }

    // What a rule can read of the evidence: each kind's kept lines, and every fact the evidence computes across lines.
    private static string Project(object evidence, SessionLines lines, IReadOnlyList<LineKind> kinds)
    {
        IEnumerable<string> byKind = kinds.Select(kind => $"{kind.Name}: {string.Join(", ", Kept(lines, [kind]))}");
        IEnumerable<string> computed = evidence is SessionLines
            ? []
            : evidence.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.Name is not "Session" && property.GetIndexParameters().Length == 0)
                .Select(property => $"{property.Name}: {Dump(property.GetValue(evidence))}");
        return string.Join('\n', byKind.Concat(computed));
    }

    // What step 9 reads of the decisive lines: the first of each kind across the logs, and the most frames.
    private static string Weighed(DecisiveEvidence decisive) =>
        string.Join('\n', FeedLog.Decisive.All.Select((kind, at) => $"{kind.Local}: {Dump(decisive.First(kinds => kinds.All[at]))}").Append($"frames: {decisive.MostFrames}"));

    private static string Dump(object? value) => value switch
    {
        null => "null",
        string text => text,
        IEnumerable items => $"[{string.Join(", ", items.Cast<object?>().Select(Dump))}]",
        _ => value.ToString() ?? "null",
    };
}
