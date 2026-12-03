using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Diagnosis.Rules;

namespace SecondLight.Core.Tests.Diagnosis.Rules;

/// <summary>Step 9 weighs the helper's frames only when its run is the launch the feed log describes.</summary>
[TestClass]
public sealed class DiagnosisLogsTests
{
    private const string Feed = "10:00:00.000  [feed32] host spawned (pid 1)";

    [TestMethod]
    public void A_helper_run_tied_to_the_feed_s_launch_adds_its_frames() =>
        Assert.AreEqual(2, Logs("10:00:01.000  [host] frame 1 evaluated\n10:00:02.000  [host] frame 2 evaluated").Decisive.MostFrames);

    [TestMethod]
    public void A_helper_run_from_another_launch_adds_none() =>
        Assert.AreEqual(0, Logs("08:00:01.000  [host] frame 1 evaluated\n08:00:02.000  [host] frame 2 evaluated").Decisive.MostFrames);

    private static DiagnosisLogs Logs(string host)
    {
        DateTimeOffset written = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        return DiagnosisInputs.Nothing.Logs with
        {
            Feed = FeedLog.Read(LogText.Of(Feed, written), null),
            Host = HostLog.Read(LogText.Of(host, written), null),
        };
    }
}
