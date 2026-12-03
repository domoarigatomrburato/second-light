using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>Line kinds: their names, what the report keeps of them, and the lines a session reads as them.</summary>
[TestClass]
public sealed partial class LineKindTests
{
    private static readonly LineKind<long?> _delivered = LineKind.Of("feed", "frame-delivered", Delivered(), line => LogNumbers.Whole(line.Group("frame")));

    private static readonly LineKind _anyFeed = LineKind.Of("feed", "any-line", Feed());

    [TestMethod]
    public void Kind_names_are_unique_across_the_readers_and_well_formed() =>
        Assert.IsEmpty(Problems(LineKinds.All), string.Join('\n', Problems(LineKinds.All)));

    [TestMethod]
    public void The_check_of_names_finds_a_repeated_name_and_malformed_ones()
    {
        Regex any = Delivered();

        string[] problems = Problems(
        [
            LineKind.Of("feed", "frame-delivered", any),
            LineKind.Of("feed", "frame-delivered", any),
            LineKind.Of("bridge", "Frame_delivered", any),
            LineKind.Of("feed", "helper.ready", any),
        ]);

        Assert.HasCount(3, problems);
        StringAssert.Contains(problems[0], "feed.frame-delivered", StringComparison.Ordinal);
        StringAssert.Contains(problems[1], "bridge.Frame_delivered", StringComparison.Ordinal);
        StringAssert.Contains(problems[2], "feed.helper.ready", StringComparison.Ordinal);
    }

    [TestMethod]
    public void Every_kind_says_which_of_its_lines_the_report_keeps() =>
        Assert.IsEmpty(LineKinds.All.Where(kind => kind.Keep is not { Lines: > 0 }).Select(kind => kind.Name));

    [TestMethod]
    public void A_kind_keeps_its_newest_line_unless_its_reader_says_otherwise()
    {
        Assert.AreEqual(LineKeep.Newest, _anyFeed.Keep);
        Assert.AreEqual(LineKeep.FirstStamped, HostLog.Said.Keep);
        Assert.AreEqual(LineKeep.All, ReshadeLog.AddOnRegistered.Keep);
        Assert.AreEqual(LineKeep.FirstAndNewest(1), BridgeLog.Frame.Keep);
        Assert.AreEqual(LineKeep.FirstAndNewest(3), FeedLog.Decisive.FeedRate.Keep);
        Assert.AreEqual(new LineKeep(KeepRule.Newest, 3), BridgeLog.Rate.Keep);
        Assert.AreEqual(new LineKeep(KeepRule.Block, 4), BridgeLog.CrashRecorded.Keep);
    }

    [TestMethod]
    public void A_kind_reads_the_lines_it_matches_with_their_text_clock_number_and_value()
    {
        // Feed log lines of case 017's shape.
        const string text = "22:23:52.429  [feed] frame 1 delivered\n22:23:52.430  [feed] Depth  1920x1080\r\n\n22:23:53.001  [feed] frame 600 delivered\n";

        var session = SessionLines.Of(text, [_delivered]);
        IReadOnlyList<Fact<long?>> frames = session.Facts(_delivered);

        Assert.HasCount(2, frames);
        Assert.AreSame(_delivered, frames[0].Line.Kind);
        Assert.AreEqual("22:23:52.429  [feed] frame 1 delivered", frames[0].Line.Text);
        Assert.AreEqual(new TimeSpan(0, 22, 23, 52, 429), frames[0].Line.Clock);
        Assert.AreEqual(3, frames[1].Line.Number);
        Assert.AreEqual(600, frames[1].Value);
        Assert.AreEqual("600", frames[1].Line.Group("frame"));
        Assert.IsNull(frames[1].Line.Group("absent"));
        Assert.AreEqual(2, session.After(frames[0].Line));
    }

    [TestMethod]
    public void A_kind_does_not_read_the_look_alike() =>
        Assert.IsEmpty(SessionLines.Of("22:23:52.429  [feed] frame 1 deliver\n22:23:52.429  [feed] a frame 1 delivered by hand\n[feed] frame x delivered\n", [_delivered]).Lines);

    [TestMethod]
    public void A_line_without_a_stamp_is_read_with_no_clock() =>
        Assert.IsNull(SessionLines.Of("...\ncut-off [feed] frame 7 delivered", [_delivered]).Last(_delivered)?.Line.Clock);

    [TestMethod]
    public void A_line_is_read_once_for_each_kind_it_matches_in_the_order_of_the_text()
    {
        const string text = "10:00:00.000  [feed] frame 1 delivered\n10:00:01.000  [feed] other\n";

        IReadOnlyList<LogLine> lines = SessionLines.Of(text, [_delivered, _anyFeed]).Lines;

        CollectionAssert.AreEqual(
            (string[])["feed.frame-delivered", "feed.any-line", "feed.any-line"],
            lines.Select(line => line.Kind.Name).ToArray());
        CollectionAssert.AreEqual((int[])[0, 0, 1], lines.Select(line => line.Number).ToArray());
    }

    [TestMethod]
    public void A_gated_kind_reads_no_line_without_its_words()
    {
        var gated = LineKind.Of("feed", "gated", Feed(), gate: new LineGate("[NRPRE]", "dlssnr"));

        IReadOnlyList<LogLine> lines = SessionLines.Of("10:00:00.000  [feed] [NRPRE] said\n10:00:01.000  [feed] DLSSNR said\n10:00:02.000  [feed] other", [gated]).Lines;

        CollectionAssert.AreEqual((int[])[0, 1], lines.Select(line => line.Number).ToArray());
    }

    [TestMethod]
    public void A_line_equals_another_by_what_it_is_not_by_how_it_was_matched()
    {
        LogLine read = SessionLines.Of("10:00:00.000  [feed] frame 1 delivered", [_delivered]).Lines[0];
        LogLine built = new(_delivered, read.Text, read.Clock, read.Number);

        Assert.AreEqual(read, built);
        Assert.AreEqual(read.GetHashCode(), built.GetHashCode());
        Assert.AreEqual("feed.frame-delivered", _delivered.ToString());
    }

    /// <summary>The problems with a list of kinds: a name used twice, one that is not lowercase words joined by '-' in a reader's name and a local name joined by '.'.</summary>
    internal static string[] Problems(IReadOnlyList<LineKind> kinds) =>
    [
        .. kinds.GroupBy(kind => kind.Name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => $"{group.Key} is listed twice"),
        .. kinds.Where(kind => !CatalogueTexts.IsWellFormedId(kind.Name) || kind.Local.Contains('.', StringComparison.Ordinal))
            .Select(kind => $"{kind.Name} is not lowercase words joined by '-' in a reader's name and a local name joined by '.'"),
    ];

    [GeneratedRegex(@"^\S+\s+\[feed\] frame (?<frame>\d+) delivered$", RegexOptions.CultureInvariant)]
    private static partial Regex Delivered();

    [GeneratedRegex(@"^\S+\s+\[feed\] ", RegexOptions.CultureInvariant)]
    private static partial Regex Feed();
}
