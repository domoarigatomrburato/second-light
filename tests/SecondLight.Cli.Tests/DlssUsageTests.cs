using SecondLight.Core.DlssUpdates;

namespace SecondLight.Cli.Tests;

/// <summary>The DLSS update's options given wrongly (cli.md, "The DLSS update" and the option rows): usage errors and notes.</summary>
[TestClass]
public sealed class DlssUsageTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public void Every_refusal_an_update_may_go_past_has_its_anyway_option() =>
        CollectionAssert.AreEquivalent(DlssRefusals.Allowable.ToArray(), DlssArguments.AnywayRows.Select(row => row.Kind).ToArray());

    [TestMethod]
    [DataRow("error: --route applies to an install, not to --dlss-update", "--dlss-update", "--route", "native")]
    [DataRow("error: --no-gpu-pref applies to an install, not to --dlss-restore", "--dlss-restore", "--no-gpu-pref")]
    [DataRow("error: --dlss-update and --dlss-restore cannot be used together", "--dlss-update", "--dlss-restore")]
    [DataRow("error: --check and --dlss-update cannot be used together", "--check", "--dlss-update")]
    [DataRow("error: --remove and --dlss-restore cannot be used together", "--dlss-restore", "--remove")]
    [DataRow("error: --family takes one of: dlss, dlssg, dlssd", "--dlss-update", "--family", "dlss2")]
    public async Task A_usage_error_exits_2_and_touches_nothing(string error, params string[] arguments)
    {
        using CliBed bed = new(testContext);
        Core.Tests.TestBeds.TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, [bed.Root, .. arguments]);

        Assert.AreEqual(2, result.Code);
        Assert.AreEqual(error + "\n", result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    [DataRow("note: --family applies to --dlss-update and --dlss-restore only; ignored here", "--family", "dlss")]
    [DataRow("note: --anticheat-anyway applies to --dlss-update only; ignored here", "--anticheat-anyway")]
    [DataRow("note: --kept-anyway applies to --dlss-update only; ignored here", "--kept-anyway")]
    public async Task A_DLSS_option_with_check_is_a_note_and_ignored(string note, params string[] arguments)
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, [bed.Root, "--check", .. arguments]);

        Assert.AreEqual((await bed.RunAsync(Ct, bed.Root, "--check")).Out, result.Out);
        StringAssert.StartsWith(result.Error, note + "\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("--anticheat-anyway")]
    [DataRow("--kept-anyway")]
    public async Task An_anyway_option_with_a_restore_is_a_note(string option)
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-restore", option);

        Assert.AreEqual(0, result.Code);
        Assert.AreEqual($"note: {option} applies to --dlss-update only; ignored here\n", result.Error);
    }

    [TestMethod]
    public async Task An_update_of_a_folder_with_no_executable_is_refused_as_an_install_is()
    {
        using var bed = CliBed.WithoutExecutable(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-update");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: no executable found in <game>\n", result.Error);
        Assert.AreEqual("", result.Out);
    }

    [TestMethod]
    public async Task The_usage_text_names_the_DLSS_options()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, "--help");

        foreach (string option in new[] { "--dlss-update", "--dlss-restore", "--family <name>", "--anticheat-anyway", "--kept-anyway" })
        {
            Assert.Contains(option, result.Out);
        }
    }
}
