using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.Gpu;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>What the driver means for the route, said once: on the driver lines, not again among the check's warnings.</summary>
[TestClass]
public sealed class DriverLineTests(TestContext testContext)
{
    private const string DriverLabel = "driver  : ";

    [TestMethod]
    public async Task A_driver_warning_is_said_once_on_its_driver_line_and_not_again_as_a_warning()
    {
        using CliBed bed = OnDriver62140();

        CliResult result = await bed.RunAsync(testContext.CancellationToken, bed.Root, "--check");

        Assert.AreEqual(0, result.Code, result.Error);
        string[] lines = result.Out.Split('\n');
        string[] driver = [.. lines.Where(line => line.StartsWith(DriverLabel, StringComparison.Ordinal)).Select(line => line[DriverLabel.Length..])];
        Assert.IsNotEmpty(driver, result.Out);
        foreach (string warning in driver)
        {
            Assert.AreEqual(1, lines.Count(line => line.EndsWith(warning, StringComparison.Ordinal)), result.Out);
        }
    }

    // A Direct3D 11 game on driver 621.40 (nvapi 32.0.16.2140), where the feeder's renodx-dlss5 is pinned: two driver warnings,
    // as on Battle Chasers (2026-12-02).
    private CliBed OnDriver62140()
    {
        CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("d3d11.dll")));
        bed.Bed.Fakes.Card.Reading = new([GpuReadings.Card("NVIDIA GeForce RTX 4070")], "32.0.16.2140", []);
        return bed;
    }
}
