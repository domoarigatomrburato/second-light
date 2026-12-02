namespace SecondLight.Cli.Tests;

/// <summary>The DLSS update's options given wrongly (cli.md, "The DLSS update" and the option rows): usage errors and notes.</summary>
[TestClass]
public sealed class DlssUsageTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow("--dlss-update", "--route", "native", "error: --route applies to an install, not to --dlss-update")]
    [DataRow("--dlss-restore", "--no-gpu-pref", "", "error: --no-gpu-pref applies to an install, not to --dlss-restore")]
    [DataRow("--dlss-update", "--dlss-restore", "", "error: --dlss-update and --dlss-restore cannot be used together")]
    [DataRow("--check", "--dlss-update", "", "error: --check and --dlss-update cannot be used together")]
    [DataRow("--dlss-restore", "--remove", "", "error: --remove and --dlss-restore cannot be used together")]
    [DataRow("--dlss-update", "--family", "dlss2", "error: --family takes one of: dlss, dlssg, dlssd")]
    public async Task A_usage_error_exits_2_and_touches_nothing(string action, string option, string value, string error)
    {
        using CliBed bed = new(testContext);
        Core.Tests.TestBeds.TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, [bed.Root, action, option, .. value.Length > 0 ? [value] : Array.Empty<string>()]);

        Assert.AreEqual(2, result.Code);
        Assert.AreEqual(error + "\n", result.Error);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    [DataRow("--family", "dlss", "note: --family applies to --dlss-update and --dlss-restore only; ignored here")]
    [DataRow("--anticheat-anyway", "", "note: --anticheat-anyway applies to --dlss-update only; ignored here")]
    public async Task A_DLSS_option_with_check_is_a_note_and_ignored(string option, string value, string note)
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, [bed.Root, "--check", option, .. value.Length > 0 ? [value] : Array.Empty<string>()]);

        Assert.AreEqual((await bed.RunAsync(Ct, bed.Root, "--check")).Out, result.Out);
        StringAssert.StartsWith(result.Error, note + "\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Anticheat_anyway_with_a_restore_is_a_note()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-restore", "--anticheat-anyway");

        Assert.AreEqual(0, result.Code);
        Assert.AreEqual("note: --anticheat-anyway applies to --dlss-update only; ignored here\n", result.Error);
    }

    [TestMethod]
    public async Task The_usage_text_names_the_DLSS_options()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, "--help");

        foreach (string option in new[] { "--dlss-update", "--dlss-restore", "--family <name>", "--anticheat-anyway" })
        {
            Assert.Contains(option, result.Out);
        }
    }
}
