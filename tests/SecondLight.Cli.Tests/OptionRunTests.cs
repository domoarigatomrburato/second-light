using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Cli.Tests;

/// <summary>Options at run time: usage errors exit 2, a stored set that is not there, and options said to be ignored where they do not apply.</summary>
[TestClass]
public sealed class OptionRunTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_usage_error_prints_each_error_and_exits_2_writing_nothing()
    {
        using CliBed bed = new(testContext);
        TreeSnapshot before = bed.Bed.Folder();

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--remove", "--rotue", "native");

        Assert.AreEqual(2, result.Code);
        Assert.IsTrue(result.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).All(line => line.StartsWith("error: ", StringComparison.Ordinal)), result.Error);
        Assert.AreEqual("", result.Out);
        Assert.IsNull(before.Difference(bed.Bed.Folder()));
    }

    [TestMethod]
    public async Task Own_fg_naming_a_set_with_no_stored_copy_exits_2()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll()));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--route", "optiscaler", "--own-fg", "sm86");

        Assert.AreEqual(2, result.Code);
        Assert.AreEqual("error: --own-fg: no copy of sm86 is stored yet - give the path of the .dll you downloaded\n", result.Error);
    }

    [TestMethod]
    public async Task Own_fg_on_another_route_is_said_and_ignored()
    {
        using CliBed bed = new(testContext);
        Store(bed, OwnFrameGeneration.Sm86);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--route", "bridge", "--own-fg", "sm86");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("note    : --own-fg applies to --route optiscaler only; ignored here\n", result.Error);
    }

    [TestMethod]
    public async Task Own_fg_on_another_route_is_ignored_before_its_copy_is_looked_for()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--route", "bridge", "--own-fg", "sm86");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("note    : --own-fg applies to --route optiscaler only; ignored here\n", result.Error);
    }

    [TestMethod]
    public async Task Own_fg_on_a_game_that_is_not_direct3d_12_is_said_and_ignored()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("d3d11.dll")), TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll()));
        Store(bed, OwnFrameGeneration.Enabler);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--route", "optiscaler", "--own-fg", "enabler");

        Assert.AreEqual("note    : --own-fg applies to D3D12 games only (DX11 here); ignored\n", result.Error);
    }

    [TestMethod]
    public async Task Opti_build_on_another_route_is_said_and_ignored()
    {
        using CliBed bed = new(testContext);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--opti-build", "wilsjo2");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("note: --opti-build applies to --route optiscaler only; ignored here\n", result.Error);
    }

    [TestMethod]
    public async Task Own_fg_on_optiscaler_on_a_direct3d_12_game_is_taken()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll()));
        Store(bed, OwnFrameGeneration.Sm86);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--check", "--route", "optiscaler", "--own-fg", "sm86");

        Assert.AreEqual("", result.Error);
        Assert.Contains("Placing your own frame generation files", result.Out);
    }

    [TestMethod]
    public async Task An_install_with_own_fg_prints_its_warnings()
    {
        using CliBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll()));
        Store(bed, OwnFrameGeneration.Sm86);

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--route", "optiscaler", "--own-fg", "sm86");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.Contains("\n  ! ", result.Out, result.Out);
    }

    // The tool's copy of set's files in the bed's data folder.
    private static void Store(CliBed bed, OwnFrameGeneration set)
    {
        foreach (string name in set.FileNames())
        {
            Core.Tests.TestFiles.Plant(set.StoredAt(SettingNames.OwnFrameGenerationStore(bed.Bed.Host.DataFolder), name), GameFolders.Dll(name));
        }
    }
}
