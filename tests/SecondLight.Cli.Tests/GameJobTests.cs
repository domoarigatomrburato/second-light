using SecondLight.Core.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>Installs and uninstalls through the command line: the progress on a terminal, an uninstall from the record alone, Ctrl+C.</summary>
[TestClass]
public sealed class GameJobTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_install_on_a_terminal_updates_one_line_in_place()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(new CliRunOptions { Terminal = true }, Ct, bed.Root, "--route", "bridge");

        Assert.AreEqual(0, result.Code, result.Error);
        string progress = result.Out.Split('\n').Single(line => line.StartsWith('\r', StringComparison.Ordinal));
        Assert.IsGreaterThan(1, progress.Count(c => c == '\r'));
        Assert.Contains("100%", progress.Split('\r')[^1]);
    }

    [TestMethod]
    public async Task An_uninstall_works_from_the_record_once_the_executable_is_deleted()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();
        Assert.AreEqual(0, (await bed.RunAsync(Ct, bed.Root, "--route", "bridge")).Code);
        File.Delete(Path.Join(bed.Root, "Game.exe"));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--remove");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.Contains("removed: ", result.Out);
        Assert.AreEqual("removed: Game.exe", before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task Ctrl_c_during_an_install_says_it_rolled_back_exits_130_and_leaves_the_folder_as_before()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using CtrlCOn output = new(cancel);

        CliResult result = await bed.RunAsync(new CliRunOptions { Out = output }, cancel.Token, bed.Root, "--route", "bridge");

        Assert.AreEqual(130, result.Code, result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
        Assert.AreEqual("error: Nothing was written into the game folder. The install was cancelled.\n", result.Error);
    }

    [TestMethod]
    public async Task Ctrl_c_after_the_files_were_written_says_they_were_taken_back_out()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using CtrlCOn output = new(cancel, "Checking the files written");

        CliResult result = await bed.RunAsync(new CliRunOptions { Out = output }, cancel.Token, bed.Root, "--route", "bridge");

        Assert.AreEqual(130, result.Code, result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
        Assert.StartsWith("error: Nothing of it was left in the game folder", result.Error);
        Assert.EndsWith(" The install was cancelled.\n", result.Error);
    }

    [TestMethod]
    public async Task An_install_a_check_refuses_prints_each_blocker_and_exits_1()
    {
        using CliBed bed = new(testContext);
        bed.Bed.Fakes.Card.Reading = new([Core.Tests.Gpu.GpuReadings.Adapter(Core.Tests.Gpu.GpuReadings.Amd, "AMD Radeon RX 7900 XTX")], null, []);
        TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, bed.Root);

        Assert.AreEqual(1, result.Code);
        Assert.StartsWith("error: No NVIDIA graphics card found", result.Error);
        Assert.DoesNotContain("install anyway", result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task An_uninstall_while_the_game_runs_is_refused_with_exit_1()
    {
        using CliBed bed = new(testContext);
        _ = bed.Bed.Fakes.Processes.Run(Path.Join(bed.Root, "Game.exe"));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--remove");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: " + new UninstallRefused(UninstallRefusal.GameRunning).Text + "\n", result.Error);
    }

    [TestMethod]
    public async Task An_install_whose_downloads_fail_says_why_and_writes_nothing()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(new CliRunOptions { Host = bed.Offline() }, Ct, bed.Root, "--route", "bridge");

        Assert.AreEqual(1, result.Code);
        Assert.StartsWith("error: ", result.Error, result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task Ctrl_c_during_an_uninstall_has_said_what_was_removed_then_lists_what_is_left_and_exits_130()
    {
        using CliBed bed = new(testContext);
        Assert.AreEqual(0, (await bed.RunAsync(Ct, bed.Root, "--route", "bridge")).Code);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using CtrlCOn output = new(cancel, "removed: ");

        CliResult result = await bed.RunAsync(new CliRunOptions { Out = output }, cancel.Token, bed.Root, "--remove");

        Assert.AreEqual(130, result.Code, result.Error);
        Assert.AreEqual(
            "game    : Game\nremoved: dlss5-bridge.cfg\nleft    : dxgi.dll\nleft    : ReShade.ini\nleft    : nvngx_dlssnr.dll\nleft    : nvngx_dlss.dll\nleft    : dlss5-bridge.addon64\nleft    : renodx-dlss5.addon64\n",
            result.Out);
    }
}
