using System.Globalization;
using System.Text;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A log as read from its file: capped from its end, decoded with replacement, CRLF turned into LF, unreadable apart from empty.</summary>
[TestClass]
public sealed class LogTextTests
{
    [TestMethod]
    public void A_log_within_the_cap_is_read_whole_with_its_last_write_time()
    {
        using var tree = GameTree.Of(new TreeFile("ReShade.log") { Content = "one\ntwo\n"u8.ToArray(), Modified = new DateTimeOffset(2026, 10, 5, 12, 30, 0, TimeSpan.Zero) });

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 250_000);

        Assert.AreEqual(LogState.Read, log.State);
        Assert.AreEqual("one\ntwo\n", log.Text);
        Assert.IsFalse(log.Cut);
        Assert.AreEqual(new DateTimeOffset(2026, 10, 5, 12, 30, 0, TimeSpan.Zero), log.LastWrite);
    }

    [TestMethod]
    public void A_log_over_the_cap_is_read_from_its_end_and_marked_cut()
    {
        using var tree = GameTree.Of(TreeFile.Text("dlss5-feed.log", "0123456789"));

        var log = LogText.Read(tree.PathOf("dlss5-feed.log"), cap: 4);

        Assert.AreEqual("6789", log.Text);
        Assert.IsTrue(log.Cut);
        Assert.AreEqual(LogState.Read, log.State);
    }

    [TestMethod]
    public void A_log_of_exactly_the_cap_is_not_cut()
    {
        using var tree = GameTree.Of(TreeFile.Text("dlss5-feed.log", "0123"));

        var log = LogText.Read(tree.PathOf("dlss5-feed.log"), cap: 4);

        Assert.AreEqual("0123", log.Text);
        Assert.IsFalse(log.Cut);
    }

    [TestMethod]
    public void A_cap_that_cuts_inside_a_multi_byte_character_leaves_a_replacement_character_and_does_not_throw()
    {
        // "é" is C3 A9: the last 4 bytes of "éabc" start inside it.
        using var tree = GameTree.Of(TreeFile.Text("ReShade.log", "éabc"));

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 4);

        Assert.AreEqual("�abc", log.Text);
        Assert.IsTrue(log.Cut);
    }

    [TestMethod]
    public void Bytes_that_are_not_UTF8_are_replaced_not_refused()
    {
        using var tree = GameTree.Of(TreeFile.Bytes("ReShade.log", [.. "calf"u8.ToArray(), 0xE9, .. "!"u8.ToArray()]));

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 100);

        Assert.AreEqual("calf�!", log.Text);
    }

    [TestMethod]
    public void A_log_with_CRLF_line_ends_and_a_byte_order_mark_reads_as_plain_lines()
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.log", "a\r\nb\r\n"));
        TestFiles.AddByteOrderMark(tree.PathOf("ReShade.log"));

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 100);

        Assert.AreEqual("a\nb\n", log.Text);
    }

    [TestMethod]
    public void An_empty_log_is_read_and_empty()
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.log", string.Empty));

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 100);

        Assert.AreEqual(LogState.Read, log.State);
        Assert.AreEqual(string.Empty, log.Text);
        Assert.IsFalse(log.Cut);
    }

    [TestMethod]
    public void A_log_that_is_not_there_is_missing()
    {
        using var tree = GameTree.Of();

        Assert.AreEqual(LogState.Missing, LogText.Read(tree.PathOf("ReShade.log"), cap: 100).State);
        Assert.AreEqual(LogState.Missing, LogText.Read(tree.PathOf("nowhere/ReShade.log"), cap: 100).State);
    }

    [TestMethod]
    public void A_log_that_cannot_be_opened_is_unreadable_never_empty()
    {
        // A folder in the log's place is refused on every host.
        using GameTree tree = GameTree.Of().Folder("ReShade.log");

        var log = LogText.Read(tree.PathOf("ReShade.log"), cap: 100);

        Assert.AreEqual(LogState.Unreadable, log.State);
        Assert.AreNotEqual(LogState.Read, log.State);
        Assert.IsNull(log.LastWrite);
    }

    [TestMethod]
    public void A_log_that_is_not_a_valid_path_is_unreadable() => Assert.AreEqual(LogState.Unreadable, LogText.Read(string.Empty, cap: 100).State);

    [TestMethod]
    public void A_log_the_game_still_holds_open_for_writing_is_read()
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.log", "so far\n"));
        using FileStream game = new(tree.PathOf("ReShade.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

        Assert.AreEqual("so far\n", LogText.Read(tree.PathOf("ReShade.log"), cap: 100).Text);
    }

    [TestMethod]
    public void A_log_held_exclusively_is_unreadable()
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.log", "so far\n"));
        using FileStream held = new(tree.PathOf("ReShade.log"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.AreEqual(LogState.Unreadable, LogText.Read(tree.PathOf("ReShade.log"), cap: 100).State);
    }

    [TestMethod]
    public void A_log_held_in_hand_reads_as_its_text()
    {
        var log = LogText.Of("a\r\nb", new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero), cut: true);

        Assert.AreEqual(LogState.Read, log.State);
        Assert.AreEqual("a\nb", log.Text);
        Assert.IsTrue(log.Cut);
        Assert.AreEqual(new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero), log.LastWrite);
    }

    [TestMethod]
    public void The_two_states_without_text_are_told_apart_from_each_other_and_from_an_empty_log()
    {
        Assert.AreEqual(LogState.Missing, LogText.Absent.State);
        Assert.AreEqual(LogState.Unreadable, LogText.Refused.State);
        Assert.AreEqual(string.Empty, LogText.Absent.Text);
        Assert.AreEqual(string.Empty, LogText.Refused.Text);
        Assert.IsNull(LogText.Absent.LastWrite);
    }

    [TestMethod]
    public void The_bridge_log_within_its_head_and_tail_is_read_whole()
    {
        using var tree = GameTree.Of(TreeFile.Text("dlss5-bridge.log", "first\r\nsecond\r\n"));

        var log = LogText.ReadBridge(tree.PathOf("dlss5-bridge.log"));

        Assert.AreEqual("first\nsecond\n", log.Text);
        Assert.IsFalse(log.Cut);
    }

    [TestMethod]
    public void A_big_bridge_log_is_its_first_64_KiB_and_its_last_million_bytes_without_their_cut_lines_joined_by_a_line_of_dots()
    {
        // 11 000 lines of 101 bytes: the head ends inside line 649, the tail starts one byte into line 1 100.
        StringBuilder lines = new();
        for (int number = 1; number <= 11_000; number++)
        {
            _ = lines.Append(CultureInfo.InvariantCulture, $"L{number:D5} ").Append('.', 93).Append('\n');
        }

        using var tree = GameTree.Of(TreeFile.Text("dlss5-bridge.log", lines.ToString()));

        var log = LogText.ReadBridge(tree.PathOf("dlss5-bridge.log"));

        string[] kept = log.Text.Split('\n');
        Assert.IsTrue(log.Cut);
        Assert.AreEqual("L00001", kept[0][..6]);
        int dots = Array.IndexOf(kept, "...");
        Assert.AreEqual(648, dots, "the head keeps the 648 whole lines of its 64 KiB");
        Assert.AreEqual("L00648", kept[dots - 1][..6]);
        Assert.IsEmpty(kept[dots - 1][100..]);
        Assert.AreEqual(100, kept[dots - 1].Length);
        Assert.AreEqual("L01101", kept[dots + 1][..6]);
        Assert.AreEqual("L11000", kept[^2][..6]);
        Assert.IsEmpty(kept[^1]);
    }

    [TestMethod]
    public void A_big_bridge_log_with_no_line_break_in_its_head_keeps_no_head()
    {
        using var tree = GameTree.Of(TreeFile.Bytes("dlss5-bridge.log", [.. new byte[LogText.BridgeHead + LogText.BridgeTail + 10].Select(_ => (byte)'x')]));

        var log = LogText.ReadBridge(tree.PathOf("dlss5-bridge.log"));

        Assert.IsTrue(log.Text.StartsWith("\n...\n", StringComparison.Ordinal));
        Assert.IsTrue(log.Cut);
    }
}
