using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A log cut to its last session: from the last line the reader's marker matches, the whole tail when none does.</summary>
[TestClass]
public sealed class LogSessionsTests
{
    private static readonly Regex _marker = new(@"Initializing crosire's ReShade", RegexOptions.CultureInvariant);

    [TestMethod]
    public void The_text_is_cut_at_the_start_of_the_last_line_with_the_marker()
    {
        const string text = "18:00:00:001 [1] | INFO  | Initializing crosire's ReShade version 6.\n18:00:01:000 [1] | INFO  | old\n18:09:00:001 [2] | INFO  | Initializing crosire's ReShade version 6.\n18:09:01:000 [2] | INFO  | new\n";

        Assert.AreEqual("18:09:00:001 [2] | INFO  | Initializing crosire's ReShade version 6.\n18:09:01:000 [2] | INFO  | new\n", LogSessions.Last(text, _marker));
    }

    [TestMethod]
    public void A_tail_the_cap_cut_inside_the_session_is_kept_whole()
    {
        const string text = "e line\n18:09:01:000 [2] | INFO  | midway\n";

        Assert.AreEqual(text, LogSessions.Last(text, _marker));
    }

    [TestMethod]
    public void A_marker_on_the_first_line_keeps_the_whole_text()
    {
        const string text = "Initializing crosire's ReShade\nrest\n";

        Assert.AreEqual(text, LogSessions.Last(text, _marker));
    }

    [TestMethod]
    public void A_marker_on_the_last_line_cuts_to_it_with_or_without_a_final_line_break()
    {
        Assert.AreEqual("Initializing crosire's ReShade", LogSessions.Last("old\nInitializing crosire's ReShade", _marker));
        Assert.AreEqual("Initializing crosire's ReShade\n", LogSessions.Last("old\nInitializing crosire's ReShade\n", _marker));
    }

    [TestMethod]
    public void The_marker_is_matched_against_the_line_alone_so_an_anchor_holds_and_a_carriage_return_read_from_the_file_does_not_hide_it()
    {
        Regex anchored = new(@"^\d\d:\d\d:\d\d\.\d{3}\s+dlss5-feed\S*\s.*attached[.;]$", RegexOptions.CultureInvariant);
        const string text = "18:00:00.000  dlss5-feed 1 attached.\r\n18:00:01.000  frame 1 delivered\r\n19:00:00.000  dlss5-feed 1 attached.\r\n19:00:01.000  frame 2 delivered\r\n";

        string read = LogText.Of(text, DateTimeOffset.UnixEpoch).Text;

        Assert.AreEqual("19:00:00.000  dlss5-feed 1 attached.\n19:00:01.000  frame 2 delivered\n", LogSessions.Last(read, anchored));
    }

    [TestMethod]
    public void An_empty_text_has_no_session() => Assert.AreEqual(string.Empty, LogSessions.Last(string.Empty, _marker));
}
