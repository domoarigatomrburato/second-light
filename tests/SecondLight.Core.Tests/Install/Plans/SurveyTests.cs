using SecondLight.Core.Executables;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What the survey sees of the files below the executable a plan may look at: whose they are, and the facts their rows ask for.</summary>
[TestClass]
public sealed class SurveyTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_file_below_the_executable_is_seen_with_the_architecture_its_row_asks_for()
    {
        using PlanBed bed = new(TreeFile.Bytes("bin/win64/shaderapidx9.dll", new TestPe().ToBytes()), TreeFile.Bytes("bin/shaderapidx9.dll", new TestPe(TestPe.I386).ToBytes()));

        FolderSurvey survey = await SurveyAsync(bed);

        Assert.IsTrue(survey.At("bin/win64/shaderapidx9.dll") is { Ours: false, Content: null, Architecture: Bitness.Bits64, Version: null });
        Assert.AreEqual(Bitness.Bits32, survey.At("bin/shaderapidx9.dll")?.Architecture);
    }

    [TestMethod]
    public async Task A_file_is_seen_with_the_version_its_row_asks_for_and_no_architecture()
    {
        using PlanBed bed = new(TreeFile.Bytes("d3dcompiler_47.dll", PlanRuns.Compiler("10.0.17763.1")));

        FolderSurvey survey = await SurveyAsync(bed);

        Assert.IsTrue(survey.At("d3dcompiler_47.dll") is { Ours: false, Version: "10.0.17763.1", Architecture: null });
    }

    [TestMethod]
    public async Task A_file_whose_architecture_cannot_be_read_is_seen_without_one()
    {
        using PlanBed bed = new(TreeFile.Text("bin/shaderapidx9.dll", "not a binary"));

        FolderSurvey survey = await SurveyAsync(bed);

        Assert.IsTrue(survey.At("bin/shaderapidx9.dll") is { Architecture: null });
    }

    [TestMethod]
    public async Task A_name_no_row_declares_is_not_read()
    {
        using PlanBed bed = new(TreeFile.Bytes("bin/win64/other.dll", new TestPe().ToBytes()), TreeFile.Bytes("host64/dxgi.dll", new TestPe().ToBytes()));

        FolderSurvey survey = await SurveyAsync(bed);

        Assert.IsNull(survey.At("bin/win64/other.dll"));
        Assert.IsNull(survey.At("host64/dxgi.dll"));
    }

    // The folder as the last plan surveyed it.
    private async Task<FolderSurvey> SurveyAsync(PlanBed bed)
    {
        _ = await bed.PlanAsync(Ct);
        return bed.Survey!;
    }
}
