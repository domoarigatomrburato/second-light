using SecondLight.Core.Install;
using SecondLight.Core.Tests.Archives;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// The preview of files only a download reveals: listed when an earlier install kept the package, one pattern line otherwise.
/// </summary>
[TestClass]
public sealed class PatternTests(TestContext testContext)
{
    // The previous install's components, the patterns' own among them.
    private static readonly Dictionary<string, string> _placedBefore = new() { ["shaders"] = "1.0", ["optiscaler"] = "1.0" };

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
        PlacePattern shaders = new("reshade-shaders/Shaders/*.fx", "shaders", "Shaders");

        Assert.IsTrue(shaders.Covers(pattern, Path.Join(game, "reshade-shaders", "shaders", "sub", "b.FX"), _placedBefore));
        Assert.IsFalse(shaders.Covers(pattern, Path.Join(game, "reshade-shaders", "Shaders", "b.fxh"), _placedBefore));
        Assert.IsFalse(shaders.Covers(pattern, Path.Join(game, "reshade-shaders", "a.fx"), _placedBefore));
    }

    [TestMethod]
    public void A_pattern_leaves_out_the_names_it_excludes_in_any_folder_and_places_a_renamed_member_under_its_new_name()
    {
        PlacePattern package = new("*", "optiscaler", "")
        {
            Excluded = ["*.pdb", "setup_windows.bat"],
            Renamed = new Dictionary<string, string> { ["OptiScaler.dll"] = "winmm.dll" },
        };

        Assert.AreEqual("winmm.dll", package.PlacedAs("optiscaler.DLL"));
        Assert.AreEqual("Licenses/LICENSE.txt", package.PlacedAs("Licenses/LICENSE.txt"));
        Assert.IsNull(package.PlacedAs("D3D12/OptiScaler.PDB"));
        Assert.IsNull(package.PlacedAs("setup_windows.bat"));
    }

    [TestMethod]
    public void A_pattern_covers_what_it_places_and_the_renamed_name_not_the_members_own_name_or_a_left_out_one()
    {
        string game = Path.Join(Path.GetTempPath(), "Game");
        string pattern = Path.Join(game, "*");
        PlacePattern package = new("*", "optiscaler", "")
        {
            Excluded = ["*.pdb"],
            Renamed = new Dictionary<string, string> { ["OptiScaler.dll"] = "winmm.dll" },
        };

        Assert.IsTrue(package.Covers(pattern, Path.Join(game, "winmm.dll"), _placedBefore));
        Assert.IsTrue(package.Covers(pattern, Path.Join(game, "Licenses", "LICENSE.txt"), _placedBefore));
        Assert.IsFalse(package.Covers(pattern, Path.Join(game, "OptiScaler.dll"), _placedBefore));
        Assert.IsFalse(package.Covers(pattern, Path.Join(game, "OptiScaler.pdb"), _placedBefore));
    }

    [TestMethod]
    public void Before_its_download_a_pattern_covers_only_the_renamed_name_when_the_previous_install_placed_another_component()
    {
        string game = Path.Join(Path.GetTempPath(), "Game");
        string pattern = Path.Join(game, "*");
        PlacePattern package = new("*", "optiscaler", "") { Renamed = new Dictionary<string, string> { ["OptiScaler.dll"] = "dxgi.dll" } };
        Dictionary<string, string> reShade = new() { ["reshade"] = "6.8.0" };

        Assert.IsTrue(package.Covers(pattern, Path.Join(game, "dxgi.dll"), reShade));
        Assert.IsFalse(package.Covers(pattern, Path.Join(game, "ReShade.ini"), reShade));
    }
}
