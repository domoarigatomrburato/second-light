using SecondLight.Core.Tests.Install;

namespace SecondLight.Cli.Tests;

/// <summary>The check's installed line as the folder's record reads.</summary>
[TestClass]
public sealed class RecordLineTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_check_of_a_folder_set_up_with_a_route_this_version_no_longer_knows_says_installed_route_unknown_and_uninstall_first()
    {
        using CliBed bed = new(testContext);
        Recorded.Plant(bed.Root, Recorded.Install().WithUnknownReplay());

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check");

        Assert.Contains("installed: yes, route unknown\n", result.Out);
        Assert.Contains("status   : " + ReplayBeds.Refusal, result.Out);
    }

    [TestMethod]
    public async Task A_check_of_a_folder_installed_says_yes()
    {
        using CliBed bed = new(testContext);
        Recorded.Plant(bed.Root, Recorded.Install());

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check");

        Assert.Contains("installed: yes\n", result.Out);
    }
}
