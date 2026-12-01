using System.Diagnostics;
using System.Globalization;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;

namespace SecondLight.Core.Tests.Diagnostics;

// TEMPORARY (M5 a): the three slowest crash replays timed on this host; reported as an inconclusive message.
[TestClass]
public sealed class ReplayTimingProbe(TestContext testContext)
{
    [TestMethod]
    [Timeout(180_000, CooperativeCancellation = true)]
    public async Task How_long_the_slowest_replays_take()
    {
        RouteInstallReplayTests.Serve(testContext);
        try
        {
            RouteInstallReplayTests tests = new(testContext);
            long a = Stopwatch.GetTimestamp();
            await tests.A_crash_at_any_change_of_a_fresh_install_is_recovered_to_nothing_or_the_install(AgreementShapes.HelperProcess, RouteId.Feeder);
            long b = Stopwatch.GetTimestamp();
            await tests.A_crash_at_any_change_of_a_route_switch_is_recovered_to_the_previous_route_or_the_new_one(RouteId.Feeder, RouteId.Standalone);
            long c = Stopwatch.GetTimestamp();
            await tests.A_crash_at_any_change_of_a_switch_releasing_a_graphics_preference_at_commit_is_recovered_to_one_route();
            long d = Stopwatch.GetTimestamp();
            Assert.Inconclusive(string.Create(CultureInfo.InvariantCulture, $"REPLAYS fresh feeder {Stopwatch.GetElapsedTime(a, b).TotalSeconds:F1} s, feeder to standalone {Stopwatch.GetElapsedTime(b, c).TotalSeconds:F1} s, graphics preference {Stopwatch.GetElapsedTime(c, d).TotalSeconds:F1} s"));
        }
        finally
        {
            RouteInstallReplayTests.StopServing();
        }
    }
}
