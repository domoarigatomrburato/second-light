using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>Line kinds: their names, the readers' list of them, and the lines read as them.</summary>
[TestClass]
public sealed partial class LineKindTests
{
    private static readonly LineKind _delivered = new("feed.frame-delivered", "feed", Delivered());

    private static readonly LineKind _anyFeed = new("feed.any-line", "feed", Feed());

    [TestMethod]
    public void Kind_names_are_unique_across_the_readers_and_well_formed() =>
        Assert.IsEmpty(Problems(LineKinds.All), string.Join('\n', Problems(LineKinds.All)));

    [TestMethod]
    public void The_check_of_names_finds_a_repeated_name_a_malformed_one_and_one_outside_its_reader()
    {
        Regex any = Delivered();

        string[] problems = Problems(
        [
            new("feed.frame-delivered", "feed", any),
            new("feed.frame-delivered", "feed", any),
            new("bridge.Frame_delivered", "bridge", any),
            new("helper.ready", "feed", any),
            new("feedback.ready", "feed", any),
        ]);

        Assert.HasCount(4, problems);
        StringAssert.Contains(problems[0], "feed.frame-delivered", StringComparison.Ordinal);
        StringAssert.Contains(problems[1], "bridge.Frame_delivered", StringComparison.Ordinal);
        StringAssert.Contains(problems[2], "helper.ready", StringComparison.Ordinal);
        StringAssert.Contains(problems[3], "feedback.ready", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_kind_reads_the_lines_it_matches_with_their_text_clock_and_groups()
    {
        // Feed log lines of case 017's shape.
        const string text = "22:23:52.429  [feed] frame 1 delivered\n22:23:52.430  [feed] Depth  1920x1080\r\n22:23:53.001  [feed] frame 600 delivered\n";

        LogLine[] lines = [.. _delivered.In(text)];

        Assert.HasCount(2, lines);
        Assert.AreSame(_delivered, lines[0].Kind);
        Assert.AreEqual("22:23:52.429  [feed] frame 1 delivered", lines[0].Text);
        Assert.AreEqual(new TimeSpan(0, 22, 23, 52, 429), lines[0].Clock);
        Assert.AreEqual("600", lines[1].Match.Groups["frame"].Value);
    }

    [TestMethod]
    public void A_kind_does_not_read_the_look_alike() => Assert.IsEmpty(_delivered.In("22:23:52.429  [feed] frame 1 deliver\n22:23:52.429  [feed] a frame 1 delivered by hand\n[feed] frame x delivered\n"));

    [TestMethod]
    public void A_line_without_a_stamp_is_read_with_no_clock()
    {
        LogLine line = _delivered.In("...\ncut-off [feed] frame 7 delivered").Single();

        Assert.IsNull(line.Clock);
    }

    [TestMethod]
    public void A_line_is_read_once_for_each_kind_it_matches_in_the_order_of_the_text()
    {
        const string text = "10:00:00.000  [feed] frame 1 delivered\n10:00:01.000  [feed] other\n";

        LogLine[] lines = [.. LogLines.Of(text, [_delivered, _anyFeed])];

        CollectionAssert.AreEqual(
            (string[])["feed.frame-delivered", "feed.any-line", "feed.any-line"],
            lines.Select(line => line.Kind.Name).ToArray());
        CollectionAssert.AreEqual(
            (string[])["10:00:00.000  [feed] frame 1 delivered", "10:00:00.000  [feed] frame 1 delivered", "10:00:01.000  [feed] other"],
            lines.Select(line => line.Text).ToArray());
    }

    /// <summary>The problems with a list of kinds: a name used twice, one that is not lowercase words joined by '-' in parts joined by '.', one that does not start with its reader's name and a dot.</summary>
    internal static string[] Problems(IReadOnlyList<LineKind> kinds) =>
    [
        .. kinds.GroupBy(kind => kind.Name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => $"{group.Key} is listed twice"),
        .. kinds.Where(kind => !CatalogueTexts.IsWellFormedId(kind.Name)).Select(kind => $"{kind.Name} is not lowercase words joined by '-' in parts joined by '.'"),
        .. kinds.Where(kind => !kind.Name.StartsWith(kind.Reader + ".", StringComparison.Ordinal)).Select(kind => $"{kind.Name} does not start with its reader's name {kind.Reader}"),
    ];

    [GeneratedRegex(@"^\S+\s+\[feed\] frame (?<frame>\d+) delivered$", RegexOptions.CultureInvariant)]
    private static partial Regex Delivered();

    [GeneratedRegex(@"^\S+\s+\[feed\] ", RegexOptions.CultureInvariant)]
    private static partial Regex Feed();
}
