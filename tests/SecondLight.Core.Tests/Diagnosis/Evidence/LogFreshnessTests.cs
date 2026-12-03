using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>Whether a log describes this install: written no earlier than 60 s before it.</summary>
[TestClass]
public sealed class LogFreshnessTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow(-61, nameof(LogAge.BeforeInstall))]
    [DataRow(-60, nameof(LogAge.SinceInstall))]
    [DataRow(-59, nameof(LogAge.SinceInstall))]
    [DataRow(0, nameof(LogAge.SinceInstall))]
    [DataRow(3600, nameof(LogAge.SinceInstall))]
    public void A_log_older_than_the_install_by_more_than_the_slack_is_from_before_it(int seconds, string age) =>
        Assert.AreEqual(Enum.Parse<LogAge>(age), LogFreshness.Of(_installed.AddSeconds(seconds), _installed));

    [TestMethod]
    public void A_log_with_no_write_time_or_no_install_time_is_undated()
    {
        Assert.AreEqual(LogAge.Undated, LogFreshness.Of(null, _installed));
        Assert.AreEqual(LogAge.Undated, LogFreshness.Of(_installed, null));
    }

    [TestMethod]
    public void A_log_read_from_a_file_is_judged_by_its_last_write()
    {
        using var tree = GameTree.Of(new TreeFile("ReShade.log") { Content = "x"u8.ToArray(), Modified = _installed.AddMinutes(-5) });

        Assert.AreEqual(LogAge.BeforeInstall, LogFreshness.Of(LogText.Read(tree.PathOf("ReShade.log"), cap: 10).LastWrite, _installed));
    }
}
