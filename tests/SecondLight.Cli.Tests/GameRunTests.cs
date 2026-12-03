using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>Checking and acting on a game through the command line: a check writes nothing, the job lock held by the app or refused, a route not offered, a folder with no executable.</summary>
[TestClass]
public sealed class GameRunTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_check_writes_nothing_in_the_game_folder_the_data_folder_or_the_registry()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot game = bed.Bed.Folder();
        var data = TreeSnapshot.Of(bed.Bed.Host.DataFolder);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check");

        Assert.AreEqual(0, result.Code);
        Assert.IsNull(game.Difference(bed.Bed.Folder()));
        Assert.IsNull(data.Difference(TreeSnapshot.Of(bed.Bed.Host.DataFolder)));
        Assert.AreEqual("", bed.Bed.Fakes.User.Snapshot());
    }

    [TestMethod]
    public async Task A_job_of_the_app_is_waited_for_and_said_once()
    {
        using CliBed bed = new(testContext);
        using WatchedLines error = new();
        IAsyncDisposable held = await bed.Bed.HoldAsync("install on Other Game", Ct);
        Task<CliResult> run;
        try
        {
            run = bed.RunAsync(new CliRunOptions { Error = error }, Ct, bed.Root, "--remove");
            await error.Written.WaitAsync(Ct);
        }
        finally
        {
            await held.DisposeAsync();
        }

        CliResult result = await run;

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("waiting for the app to finish install on Other Game\n", result.Error);
    }

    [TestMethod]
    public async Task A_job_lock_held_by_an_administrator_copy_is_refused_with_exit_1()
    {
        using CliBed bed = new(testContext);
        CliHost refusing = bed.Host(_ => bed.Bed.ServiceOpening(_ => throw new UnauthorizedAccessException("Access to the path is denied.")));

        CliResult result = await bed.RunAsync(new CliRunOptions { Host = refusing }, Ct, bed.Root, "--remove");

        Assert.AreEqual(1, result.Code);
        Assert.StartsWith("error: Another copy of Second Light running as administrator holds the job lock", result.Error);
    }

    [TestMethod]
    public async Task A_route_the_game_is_not_offered_is_refused_with_the_options()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--route", "remix");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: route 'remix' is not available for this game (options: feeder bridge standalone renodx uplift)\n", result.Error);
        Assert.AreEqual("", result.Out);
    }

    [TestMethod]
    public async Task An_install_into_a_folder_with_no_executable_is_refused()
    {
        using var bed = CliBed.WithoutExecutable(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root);

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: no executable found in <game>\n", result.Error);
    }

    [TestMethod]
    public async Task An_install_of_a_game_whose_offer_asks_a_question_names_route_and_the_options()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", Core.Tests.Games.ServiceBed.Executable("kernel32.dll")));
        TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, bed.Root);

        Assert.AreEqual(1, result.Code);
        Assert.MatchesRegex(@"^error: no route is recommended for this game - choose one with --route \(options: [a-z ]+\)\n$", result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task An_error_the_run_did_not_expect_is_one_error_line_and_exit_1()
    {
        using CliBed bed = new(testContext);
        CliHost host = bed.Host(_ => throw new IOException("the disk went away"));

        CliResult result = await bed.RunAsync(new CliRunOptions { Host = host }, Ct, bed.Root, "--check");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: the disk went away\n", result.Error);
    }

    [TestMethod]
    public async Task A_host_that_cannot_be_composed_is_one_error_line_and_exit_1()
    {
        using StringWriter output = new();

        int code = await CliRunner.RunAsync(["Game", "--check"], () => throw new InvalidOperationException("Windows names no local app data folder"), new(output, output, Terminal: false), Ct);

        Assert.AreEqual(1, code);
        Assert.AreEqual("error: Windows names no local app data folder" + Environment.NewLine, output.ToString());
    }

    [TestMethod]
    public async Task An_install_of_a_game_no_route_is_offered_for_says_why_with_exit_1()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", new Core.Tests.Executables.TestPe(Core.Tests.Executables.TestPe.Arm64).WithImports("d3d12.dll").ToBytes()));

        CliResult result = await bed.RunAsync(Ct, bed.Root);

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: Game.exe is built for an unsupported machine type: ARM64.\n", result.Error);
    }

    [TestMethod]
    public async Task A_check_with_a_route_on_a_folder_with_no_executable_says_it_cannot_be_set_up()
    {
        using var bed = CliBed.WithoutExecutable(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--route", "bridge");

        Assert.AreEqual(1, result.Code, result.Out);
        Assert.Contains("status   : ", result.Out);
        Assert.DoesNotContain("status   : ready", result.Out);
    }
}
