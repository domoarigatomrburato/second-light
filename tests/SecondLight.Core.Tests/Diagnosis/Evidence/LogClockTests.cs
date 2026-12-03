using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The clocks the logs stamp their lines with, as a time of day, and the spans and ties between them across midnight.</summary>
[TestClass]
public sealed partial class LogClockTests
{
    private static TimeSpan At(int hours, int minutes, int seconds, int milliseconds = 0) => new(0, hours, minutes, seconds, milliseconds);

    // Each stamp is the first one a log of its kind carries in the corpus, the case beside it.
    [TestMethod]
    [DataRow("18:11:40:870 [19340] | INFO  | Registered add-on \"DLSS 5 Feed 0.13.1-beta.1\" v0.13.1.0 using ReShade API version 20.", 18, 11, 40, 870, DisplayName = "ReShade, hh:mm:ss:mmm [pid] (013)")]
    [DataRow("18:11:40.877  [feed] NeuralUplift was unset; wrote NeuralUplift=1 (neural rendering on)", 18, 11, 40, 877, DisplayName = "feed (013)")]
    [DataRow("13:20:09.511  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.", 13, 20, 9, 511, DisplayName = "bridge (101)")]
    [DataRow("01:20:34.848  [host] DLSS 5 add-on file: renodx-dlss5.addon64", 1, 20, 34, 848, DisplayName = "helper (482)")]
    [DataRow("00:29:55.085  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.", 0, 29, 55, 85, DisplayName = "bridge just past midnight (823)")]
    [DataRow("18:05:31.793 same-frame optical-flow path unavailable; internal zero-motion fallback will be used", 18, 5, 31, 793, DisplayName = "standalone (212)")]
    [DataRow("[23:40:05.187] info:  [RTX info] Neural Radiance Cache: supported", 23, 40, 5, 187, DisplayName = "Remix, bracketed (148)")]
    public void A_line_is_stamped_with_its_time_of_day(string line, int hours, int minutes, int seconds, int milliseconds) =>
        Assert.AreEqual(At(hours, minutes, seconds, milliseconds), LogClock.Stamp(line));

    [TestMethod]
    public void A_microsecond_stamp_keeps_its_microseconds()
    {
        // OptiScaler, 020.
        TimeSpan? stamp = LogClock.Stamp("[09:12:42.178267] [I] `anonymous-namespace'::DiscoverFloatSlot DLSS-NR float parameters go through vtable slot 6");

        Assert.AreEqual(At(9, 12, 42, 178) + TimeSpan.FromTicks(2670), stamp);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("...")]
    [DataRow("[feed] 18:11:40.877 not first")]
    [DataRow("18:11:40 no fraction")]
    [DataRow("18:11:40.87 two digits")]
    [DataRow("18:11:40.8771234567 seven digits")]
    [DataRow("24:00:00.000 hour out of range")]
    [DataRow("12:60:00.000 minute out of range")]
    [DataRow("12:00:60.000 second out of range")]
    [DataRow("1:11:40.877 one digit hour")]
    [DataRow("    18:11:40.877 indented")]
    public void A_line_without_a_stamp_has_no_clock(string line) => Assert.IsNull(LogClock.Stamp(line));

    [TestMethod]
    public void A_span_runs_forward_and_wraps_at_midnight()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(30), LogClock.Span(At(10, 0, 0), At(10, 0, 30)));
        Assert.AreEqual(TimeSpan.FromMinutes(2), LogClock.Span(At(23, 59, 0), At(0, 1, 0)));
        Assert.AreEqual(TimeSpan.Zero, LogClock.Span(At(10, 0, 0), At(10, 0, 0)));
        Assert.AreEqual(TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1), LogClock.Span(At(10, 0, 1), At(10, 0, 0)));
    }

    [TestMethod]
    public void An_offset_is_signed_and_takes_the_nearer_way_round_the_clock()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(5), LogClock.Offset(At(10, 0, 5), At(10, 0, 0)));
        Assert.AreEqual(TimeSpan.FromSeconds(-5), LogClock.Offset(At(10, 0, 0), At(10, 0, 5)));
        Assert.AreEqual(TimeSpan.FromSeconds(2), LogClock.Offset(At(0, 0, 1), At(23, 59, 59)));
        Assert.AreEqual(TimeSpan.FromSeconds(-2), LogClock.Offset(At(23, 59, 59), At(0, 0, 1)));
        Assert.AreEqual(TimeSpan.FromHours(-12), LogClock.Offset(At(12, 0, 0), At(0, 0, 0)));
    }

    // The bridge's rule: its attached. line falls 5 s before to 120 s after ReShade's registration line.
    [TestMethod]
    [DataRow(-5, true)]
    [DataRow(-6, false)]
    [DataRow(0, true)]
    [DataRow(120, true)]
    [DataRow(121, false)]
    public void A_clock_is_tied_between_its_bounds_ends_included(int seconds, bool tied) =>
        Assert.AreEqual(tied, LogClock.Tied(At(10, 0, 0) + TimeSpan.FromSeconds(seconds), At(10, 0, 0), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(120)));

    [TestMethod]
    public void A_tie_holds_across_midnight_either_way()
    {
        var before = TimeSpan.FromSeconds(5);
        var after = TimeSpan.FromSeconds(120);

        Assert.IsTrue(LogClock.Tied(At(0, 0, 30), At(23, 59, 50), before, after));
        Assert.IsTrue(LogClock.Tied(At(23, 59, 58), At(0, 0, 2), before, after));
        Assert.IsFalse(LogClock.Tied(At(0, 3, 0), At(23, 59, 50), before, after));
        Assert.IsFalse(LogClock.Tied(At(23, 59, 50), At(0, 0, 30), before, after));
    }

    // The helper's rule: its first stamp falls 10 s before to 180 s after the feed's host spawned line.
    [TestMethod]
    [DataRow(-10, true)]
    [DataRow(-11, false)]
    [DataRow(180, true)]
    [DataRow(181, false)]
    public void The_helpers_tie_is_ten_seconds_before_to_three_minutes_after(int seconds, bool tied) =>
        Assert.AreEqual(tied, LogClock.Tied(At(23, 59, 0) + TimeSpan.FromSeconds(seconds), At(23, 59, 0), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(180)));

    [TestMethod]
    public void Every_line_of_every_corpus_log_that_starts_like_a_stamp_is_read_as_a_clock()
    {
        string[] unread = [.. ReportCorpus.CaseNames.SelectMany(name => ReportCorpus.Case(name).Inputs["logs"]!.AsObject()
            .SelectMany(log => ((string)log.Value!["text"]!).Split('\n'))
            .Where(line => StampShaped().IsMatch(line) && LogClock.Stamp(line) is null)
            .Select(line => $"{name}: {line}"))];

        Assert.IsEmpty(unread, string.Join('\n', unread));
    }

    [GeneratedRegex(@"^\[?\d\d:\d\d:\d\d[.:]\d", RegexOptions.CultureInvariant)]
    private static partial Regex StampShaped();
}
