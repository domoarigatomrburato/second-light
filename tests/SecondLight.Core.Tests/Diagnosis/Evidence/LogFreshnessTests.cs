using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>Whether a log describes this install: written no earlier than 60 s before it.</summary>
[TestClass]
public sealed class LogFreshnessTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow(-61, true)]
    [DataRow(-60, false)]
    [DataRow(-59, false)]
    [DataRow(0, false)]
    [DataRow(3600, false)]
    public void A_log_older_than_the_install_by_more_than_the_slack_is_stale(int seconds, bool stale) =>
        Assert.AreEqual(stale, LogFreshness.IsStale(_installed.AddSeconds(seconds), _installed));

    [TestMethod]
    public void A_log_with_no_write_time_is_not_called_stale() => Assert.IsFalse(LogFreshness.IsStale(null, _installed));

    [TestMethod]
    public void A_log_read_from_a_file_is_judged_by_its_last_write()
    {
        using var tree = GameTree.Of(new TreeFile("ReShade.log") { Content = "x"u8.ToArray(), Modified = _installed.AddMinutes(-5) });

        Assert.IsTrue(LogFreshness.IsStale(LogText.Read(tree.PathOf("ReShade.log"), cap: 10).LastWrite, _installed));
    }
}
