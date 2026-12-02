using System.Globalization;

namespace SecondLight.Cli.Tests;

/// <summary>The questions about the tool itself, answered without a game, and the run on a host that is not Windows.</summary>
[TestClass]
public sealed class HelpTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow("--help")]
    [DataRow("-h")]
    public async Task Help_prints_the_usage_on_standard_output_and_exits_0(string option)
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, option);

        Assert.AreEqual(0, result.Code);
        Assert.Contains("--route", result.Out);
        Assert.Contains("--own-fg", result.Out);
        Assert.AreEqual("", result.Error);
    }

    [TestMethod]
    public async Task Help_is_english_on_a_windows_in_another_language()
    {
        using CliBed bed = new(testContext);

        // The culture flows with this test's async context and goes back when it returns.
        CultureInfo.CurrentUICulture = new("it-IT");
        CliResult result = await bed.RunAsync(Ct, "--help");

        Assert.Contains("Usage:", result.Out);
        Assert.Contains("Options:", result.Out);
    }

    [TestMethod]
    public async Task Help_with_a_folder_prints_the_usage_and_touches_nothing()
    {
        using CliBed bed = new(testContext);
        Core.Tests.TestBeds.TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--help");

        Assert.AreEqual(0, result.Code);
        Assert.Contains("--check", result.Out);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task Version_prints_the_version_alone()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, "--version");

        Assert.AreEqual(0, result.Code);
        Assert.AreEqual(CliRunner.Version + "\n", result.Out);
    }

    [TestMethod]
    public async Task Version_with_a_folder_is_a_usage_error()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--version");

        Assert.AreEqual(2, result.Code);
        Assert.AreEqual("error: --version takes no other argument\n", result.Error);
    }

    [TestMethod]
    public async Task No_arguments_print_the_usage_on_standard_error_and_exit_2()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct);

        Assert.AreEqual(2, result.Code);
        Assert.AreEqual("", result.Out);
        Assert.Contains("--route", result.Error);
    }

    [TestMethod]
    public async Task On_a_host_that_is_not_windows_a_folder_is_refused_with_one_line()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(new CliRunOptions { NoHost = true }, Ct, bed.Root, "--check");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: the command line runs on Windows only\n", result.Error);
    }

#if !WINDOWS
    [TestMethod]
    public void The_command_line_built_for_a_host_that_is_not_windows_composes_no_host() => Assert.IsNull(CliRoot.Host());
#endif

    [TestMethod]
    [DataRow("--help")]
    [DataRow("--version")]
    [DataRow("--route")]
    [DataRow("--check")]
    public async Task An_answer_without_a_game_composes_nothing(string option)
    {
        int composed = 0;
        using StringWriter output = new();

        _ = await CliRunner.RunAsync([option], () => { composed++; return null; }, new(output, output, Terminal: false), Ct);

        Assert.AreEqual(0, composed);
    }

    [TestMethod]
    public async Task The_program_answers_the_version_on_the_console()
    {
        TextWriter console = Console.Out;
        System.Text.Encoding encoding = Console.OutputEncoding;
        using StringWriter output = new();
        Console.SetOut(output);
        try
        {
            Assert.AreEqual(0, await Program.Main(["--version"]));
        }
        finally
        {
            Console.SetOut(console);
        }

        Assert.AreEqual(CliRunner.Version + Environment.NewLine, output.ToString());
        Assert.AreEqual(encoding, Console.OutputEncoding, "the console's encoding is put back");
    }

    [TestMethod]
    public void Ctrl_break_and_closing_the_console_cancel_as_ctrl_c_does() =>
        CollectionAssert.AreEquivalent(
            new[] { System.Runtime.InteropServices.PosixSignal.SIGINT, System.Runtime.InteropServices.PosixSignal.SIGQUIT, System.Runtime.InteropServices.PosixSignal.SIGTERM },
            Program.Interrupts.ToArray());

    [TestMethod]
    public void Ctrl_c_keeps_the_process_and_cancels_the_run()
    {
        using CancellationTokenSource cancel = new();
        System.Runtime.InteropServices.PosixSignalContext context = new(System.Runtime.InteropServices.PosixSignal.SIGINT);

        Program.Interrupt(cancel)(context);

        Assert.IsTrue(context.Cancel);
        Assert.IsTrue(cancel.IsCancellationRequested);
    }
}
