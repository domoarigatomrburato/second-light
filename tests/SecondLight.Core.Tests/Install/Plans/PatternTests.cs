using SecondLight.Core.Install;
using SecondLight.Core.Tests.Archives;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// The preview of files only a download reveals: listed when an earlier install kept the package, one pattern line otherwise.
/// </summary>
[TestClass]
public sealed class PatternTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_preview_lists_the_real_files_of_a_package_an_earlier_install_kept()
    {
        using PatternBed bed = new(testContext);
        bed.Keep(ArchiveFormat.Zip);

        InstallPreview preview = await bed.PreviewAsync(Ct);

        Assert.AreEqual(PatternBed.Placed, (await bed.PreviewPlanAsync(Ct)).Shaders());
        Assert.IsTrue(preview.Written is [{ IsPattern: false }, { IsPattern: false }, { IsPattern: false }]);
    }

    [TestMethod]
    [DataRow("nothing kept")]
    [DataRow("a 7z kept")]
    public async Task Without_a_package_to_list_the_preview_shows_one_pattern_line(string kept)
    {
        using PatternBed bed = new(testContext);
        if (kept == "a 7z kept")
        {
            bed.Keep(ArchiveFormat.SevenZip);
        }

        InstallPreview preview = await bed.PreviewAsync(Ct);

        Assert.IsTrue((await bed.PreviewPlanAsync(Ct)).NeedsGathering);
        Assert.Contains("reshade-shaders/Shaders/* (a pattern: the list is known after the download)", string.Join('\n', preview.Lines()));
    }

    [TestMethod]
    public void A_pattern_stands_for_the_files_below_its_folder_whose_path_from_there_matches()
    {
        string game = Path.Join(Path.GetTempPath(), "Game");
        string pattern = Path.Join(game, "reshade-shaders", "Shaders", "*.fx");

        Assert.IsTrue(PlacePattern.Matches(pattern, Path.Join(game, "reshade-shaders", "shaders", "sub", "b.FX")));
        Assert.IsFalse(PlacePattern.Matches(pattern, Path.Join(game, "reshade-shaders", "Shaders", "b.fxh")));
        Assert.IsFalse(PlacePattern.Matches(pattern, Path.Join(game, "reshade-shaders", "a.fx")));
    }
}
