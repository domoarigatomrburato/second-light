using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A reader's answer: missing and unreadable told apart from evidence, a stale log marked, a reader's exception caught at its edge.</summary>
[TestClass]
public sealed class LogReadingTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void A_missing_or_unreadable_log_has_no_evidence_and_says_which()
    {
        LogReading<FeedEvidence> missing = FeedLog.Read(LogText.Absent, _installed);
        LogReading<FeedEvidence> refused = FeedLog.Read(LogText.Refused, _installed);

        Assert.AreEqual(LogState.Missing, missing.State);
        Assert.AreEqual(LogState.Unreadable, refused.State);
        Assert.IsNull(missing.Evidence);
        Assert.IsNull(refused.Evidence);
        Assert.IsNull(refused.Failure);
        Assert.AreEqual(LogAge.Undated, refused.Age);
    }

    [TestMethod]
    public void A_log_written_more_than_a_minute_before_the_install_is_stale_and_still_read()
    {
        LogReading<FeedEvidence> stale = FeedLog.Read(LogText.Of("10:00:00.000  [feed] frame 1 delivered", _installed.AddSeconds(-61)), _installed);
        LogReading<FeedEvidence> fresh = FeedLog.Read(LogText.Of("10:00:00.000  [feed] frame 1 delivered", _installed.AddSeconds(-60), cut: true), _installed);

        Assert.AreEqual(LogAge.BeforeInstall, stale.Age);
        Assert.AreEqual(1, DecisiveEvidence.Join(stale.Evidence, null, null).MostFrames);
        Assert.AreEqual(LogAge.SinceInstall, fresh.Age);
        Assert.IsTrue(fresh.Cut);
        Assert.AreEqual(_installed.AddSeconds(-60), fresh.LastWrite);
    }

    [TestMethod]
    [DataRow("\r\n")]
    [DataRow("\r\r\n")]
    public void A_log_written_with_crlf_is_read_line_by_line_without_the_carriage_returns(string end)
    {
        FeedEvidence evidence = FeedLog.Read(LogText.Of($"10:00:00.000  dlss5-feed 1 attached.{end}10:00:01.000  [feed] frame 7 delivered{end}", _installed), _installed).Evidence!;

        Fact<long>? delivered = evidence.Session.Last(FeedLog.Decisive.FrameDelivered);
        Assert.AreEqual(7, delivered?.Value);
        Assert.AreEqual("10:00:01.000  [feed] frame 7 delivered", delivered?.Line.Text);
    }

    [TestMethod]
    public void With_no_install_record_nothing_is_dated_against_it() =>
        Assert.AreEqual(LogAge.Undated, ReshadeLog.Read(LogText.Of("x", DateTimeOffset.UnixEpoch), installed: null).Age);

    [TestMethod]
    public void An_exception_inside_a_reader_is_its_failure_not_an_answer()
    {
        InvalidOperationException thrown = new("the reader broke");

        var reading = LogReading.Of<FeedEvidence>(LogText.Of("x", _installed), _installed, _ => throw thrown);

        Assert.AreSame(thrown, reading.Failure);
        Assert.IsNull(reading.Evidence);
        Assert.AreEqual(LogState.Read, reading.State);
    }

    [TestMethod]
    public void ReShade_and_the_bridge_find_their_logs_beside_the_exe()
    {
        using var tree = GameTree.Of(
            TreeFile.Text(ReshadeLog.FileName, "10:00:00:000 [ 1] | INFO  | Registered add-on \"DLSS 5 Bridge 1.4.12\" v1.4.12.0"),
            TreeFile.Text(BridgeLog.FileName, "10:00:01.000  dlss5-bridge 1.4.12 (built Sep  5 2026 16:37:23) attached.\n"));

        LogReading<ReshadeEvidence> reshade = ReshadeLog.Read(tree.Root, _installed);
        LogReading<BridgeEvidence> bridge = BridgeLog.Read(tree.Root, _installed);

        Assert.AreEqual("DLSS 5 Bridge 1.4.12", reshade.Evidence?.Session.Facts(ReshadeLog.AddOnRegistered).Single().Value.Name);
        Assert.IsTrue(bridge.Evidence?.TiedTo(reshade.Evidence!).Tied);
    }

    [TestMethod]
    public void The_feed_finds_its_log_beside_the_exe_and_the_helper_in_host64()
    {
        using var tree = GameTree.Of(
            TreeFile.Text(FeedLog.FileName, "10:00:00.000  [feed] frame 7 delivered"),
            TreeFile.Text("host64/" + HostLog.FileName, "10:00:00.000  [host] frame 9 evaluated"));

        Assert.AreEqual(7, DecisiveEvidence.Join(FeedLog.Read(tree.Root, _installed).Evidence, null, null).MostFrames);
        Assert.AreEqual(9, DecisiveEvidence.Join(null, HostLog.Read(tree.Root, _installed).Evidence, null).MostFrames);
        Assert.AreEqual(LogState.Missing, FeedLog.Read(tree.PathOf("elsewhere"), _installed).State);
    }
}
