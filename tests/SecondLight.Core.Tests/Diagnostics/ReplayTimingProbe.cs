using System.Diagnostics;
using System.Globalization;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnostics;

// TEMPORARY (M5 a): where a crash replay's time goes on this host; reported as an inconclusive message.
[TestClass]
public sealed class ReplayTimingProbe(TestContext testContext)
{
    private static GatherBed _gather = null!;

    private readonly long[] _spent = new long[6];

    [ClassInitialize]
    public static void Serve(TestContext context) => _gather = RouteInstallBeds.Everything(context);

    [ClassCleanup]
    public static void StopServing() => _gather.Dispose();

    [TestMethod]
    [Timeout(120_000, CooperativeCancellation = true)]
    public async Task Where_the_feeder_replay_spends_its_time()
    {
        long started = Stopwatch.GetTimestamp();
        using PlanBed template = AgreementShapes.Of(AgreementShapes.HelperProcess);
        using GameTree? store = template.OwnStore();
        _ = template.Tree.Add(OwnFiles.Under(template, []));

        int changes = await TimedReplayAsync(() => Task.FromResult(template.Clone()), RouteId.Feeder);

        Assert.Inconclusive(string.Create(CultureInfo.InvariantCulture, $"TIMING changes={changes} total={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0}ms gather={Ms(5)} clone={Ms(0)} state={Ms(1)} transact={Ms(2)} recover={Ms(3)} check={Ms(4)}"));
    }

    private async Task<int> TimedReplayAsync(Func<Task<PlanBed>> build, RouteId route)
    {
        CancellationToken ct = testContext.CancellationToken;
        long at = Stopwatch.GetTimestamp();
        GatheredFiles gathered = await GatherAsync(build, route, ct);
        Ends ends = await Ends.OfAsync(await build(), gathered, route, ct);
        _ = Lap(5, at);
        for (int survives = 0; survives < ends.Changes; survives++)
        {
            at = Stopwatch.GetTimestamp();
            using PlanBed bed = await build();
            at = Lap(0, at);
            ReplayedState start = await ReplayedState.OfAsync(bed, ct);
            at = Lap(1, at);
            bed.Bed.Steps = CrashPoints.After(survives);
            _ = await bed.TransactAsync(gathered, route, ct);
            at = Lap(2, at);
            _ = await bed.Bed.RecoverAsync(ct);
            at = Lap(3, at);
            await ends.AssertOneOfAsync(start, bed, "probe", ct);
            _ = Lap(4, at);
        }

        return ends.Changes;
    }

    private string Ms(int phase) => Stopwatch.GetElapsedTime(0, _spent[phase]).TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture);

    private static async Task<GatheredFiles> GatherAsync(Func<Task<PlanBed>> build, RouteId route, CancellationToken ct)
    {
        using PlanBed first = await build();
        return (await first.GatherAsync(_gather, _gather.Components.Runs.Next(ct), route, ct)).Files;
    }

    private long Lap(int phase, long since)
    {
        long now = Stopwatch.GetTimestamp();
        _spent[phase] += now - since;
        return now;
    }
}

// TEMPORARY (M5 a): what plain file changes cost on this host.
[TestClass]
public sealed class IoTimingProbe
{
    [TestMethod]
    public void What_200_creates_renames_and_deletes_cost() => Assert.Inconclusive("IO200 " + IoMs() + "ms");

    private static string IoMs()
    {
        long started = Stopwatch.GetTimestamp();
        string folder = Directory.CreateTempSubdirectory("autopilot-io-").FullName;
        for (int i = 0; i < 200; i++)
        {
            string a = Path.Join(folder, "a" + i.ToString(CultureInfo.InvariantCulture));
            using (File.Create(a))
            {
            }

            File.Move(a, a + ".b");
            File.Delete(a + ".b");
        }

        Directory.Delete(folder, true);
        return Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture);
    }
}
