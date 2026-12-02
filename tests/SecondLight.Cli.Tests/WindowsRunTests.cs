#if WINDOWS
using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>
/// The command line as <see cref="CliRoot"/> composes it, through Windows' own running programs, folder access, machine registry
/// and free space: a default route installed into a synthetic game folder and removed, byte for byte, a check that writes
/// nothing and Ctrl+C; and where the process's own composition keeps the tool's data. Windows only, inconclusive on any other host.
/// </summary>
[TestClass]
public sealed partial class WindowsRunTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestInitialize]
    public void OnWindowsOnly()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows' own seams exist only on Windows.");
        }
    }

    [TestMethod]
    public async Task The_default_route_of_a_direct3d_12_game_installs_and_removes_byte_for_byte()
    {
        using CliBed bed = new(testContext);

        await InstallAndRemoveAsync(bed);
    }

    [TestMethod]
    public async Task The_default_route_of_a_direct3d_11_game_installs_and_removes_byte_for_byte()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("d3d11.dll")));

        await InstallAndRemoveAsync(bed);
    }

    [TestMethod]
    public async Task A_check_writes_nothing_in_the_game_folder_or_the_data_folder()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot game = bed.Bed.Folder();
        var data = TreeSnapshot.Of(bed.Bed.Host.DataFolder);

        CliResult result = await bed.RunAsync(new CliRunOptions { Host = bed.Windows() }, Ct, bed.Root, "--check");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.Contains("status   : ready", result.Out);
        game.AssertSame(bed.Bed.Folder());
        data.AssertSame(TreeSnapshot.Of(bed.Bed.Host.DataFolder));
    }

    [TestMethod]
    public async Task Ctrl_c_at_the_first_file_written_exits_130_and_leaves_the_folder_as_before()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using CtrlCOn output = new(cancel, "Placing ");

        CliResult result = await bed.RunAsync(new CliRunOptions { Host = bed.Windows(), Out = output }, cancel.Token, bed.Root);

        Assert.AreEqual(130, result.Code, result.Error);
        before.AssertSame(bed.Bed.Folder());
    }

    [TestMethod]
    public void The_process_keeps_its_data_in_second_light_below_the_local_app_data_folder()
    {
        // Composing reads the known folders and builds the seams; nothing is read or written below the data folder.
        CliHost? host = CliRoot.Host();

        Assert.AreEqual(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "second-light"), host?.DataFolder);
    }

    // The default route installed, the folder changed and the user registry as the plan left it, then removed: the folder byte
    // for byte as before and the user registry with it.
    private async Task InstallAndRemoveAsync(CliBed bed)
    {
        TreeSnapshot before = bed.Bed.Folder();
        string user = bed.Bed.Fakes.User.Snapshot();

        CliResult install = await bed.RunAsync(new CliRunOptions { Host = bed.Windows() }, Ct, bed.Root);

        Assert.AreEqual(0, install.Code, install.Error);
        Match done = Done().Match(install.Out);
        Assert.IsTrue(done.Success, install.Out);
        Assert.IsGreaterThan(0, int.Parse(done.Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.IsNotNull(before.Difference(bed.Bed.Folder()));
        Assert.AreEqual(user, bed.Bed.Fakes.User.Snapshot(), "the default route set no graphics preference and registered no layer");

        CliResult remove = await bed.RunAsync(new CliRunOptions { Host = bed.Windows() }, Ct, bed.Root, "--remove");

        Assert.AreEqual(0, remove.Code, remove.Error);
        before.AssertSame(bed.Bed.Folder());
        Assert.AreEqual(user, bed.Bed.Fakes.User.Snapshot());
    }

    [GeneratedRegex(@"^Done - (\d+) files written\.$", RegexOptions.Multiline)]
    private static partial Regex Done();
}
#endif
