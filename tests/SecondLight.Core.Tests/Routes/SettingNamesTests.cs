using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Routes;

/// <summary>The files and builds each setting's choices stand for, as the settings and the install name them.</summary>
[TestClass]
public sealed class SettingNamesTests
{
    [TestMethod]
    [DataRow(ReShadeProxy.Dxgi, "dxgi.dll")]
    [DataRow(ReShadeProxy.D3d11, "d3d11.dll")]
    [DataRow(ReShadeProxy.D3d12, "d3d12.dll")]
    [DataRow(ReShadeProxy.D3d10, "d3d10.dll")]
    [DataRow(ReShadeProxy.Opengl32, "opengl32.dll")]
    public void Each_name_reshade_loads_as_is_its_file(ReShadeProxy proxy, string file) => Assert.AreEqual(file, proxy.FileName());

    [TestMethod]
    [DataRow(OptiScalerProxy.Dxgi, "dxgi.dll")]
    [DataRow(OptiScalerProxy.Winmm, "winmm.dll")]
    [DataRow(OptiScalerProxy.Version, "version.dll")]
    [DataRow(OptiScalerProxy.Dbghelp, "dbghelp.dll")]
    [DataRow(OptiScalerProxy.D3d12, "d3d12.dll")]
    [DataRow(OptiScalerProxy.Wininet, "wininet.dll")]
    [DataRow(OptiScalerProxy.Winhttp, "winhttp.dll")]
    public void Each_name_optiscaler_loads_as_is_its_file(OptiScalerProxy proxy, string file) => Assert.AreEqual(file, proxy.FileName());

    [TestMethod]
    [DataRow(OwnFrameGeneration.Sm86, "version.dll, dlssg_sm86.ini", "dlssg_for_sm86")]
    [DataRow(OwnFrameGeneration.Sm86Winmm, "winmm.dll, dlssg_sm86.ini", "dlssg_for_sm86")]
    [DataRow(OwnFrameGeneration.Sm86Dxgi, "dxgi.dll, dlssg_sm86.ini", "dlssg_for_sm86")]
    [DataRow(OwnFrameGeneration.Sm86D3d12, "d3d12.dll, dlssg_sm86.ini", "dlssg_for_sm86")]
    [DataRow(OwnFrameGeneration.Sm86Dbghelp, "dbghelp.dll, dlssg_sm86.ini", "dlssg_for_sm86")]
    [DataRow(OwnFrameGeneration.Enabler, "dlss-enabler-headless.dll", "DLSS Enabler")]
    public void Own_frame_generation_files_go_in_under_their_names_dll_first(OwnFrameGeneration files, string names, string project)
    {
        Assert.AreEqual(names, string.Join(", ", files.FileNames()));
        Assert.AreEqual(project, files.Label());
    }

    [TestMethod]
    public void A_value_no_choice_stands_for_names_no_file()
    {
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ((ReShadeProxy)99).FileName());
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ((OptiScalerProxy)99).FileName());
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ((OwnFrameGeneration)99).FileNames());
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow(OptiScalerBuildKey.Y4my4my4m, "y4my4my4m")]
    [DataRow(OptiScalerBuildKey.Wilsjo2, "wilsjo2")]
    [DataRow(OptiScalerBuildKey.Wilsjo2Mfg, "wilsjo2-mfg")]
    [DataRow(OptiScalerBuildKey.Janblade, "janblade")]
    [DataRow(OptiScalerBuildKey.Jlrouzies, "jlrouzies")]
    public void Each_optiscaler_build_choice_installs_its_build(OptiScalerBuildKey? key, string build) =>
        Assert.AreEqual(build, new RouteSettings { OptiScalerBuild = key }.OptiScaler.Key);

    [TestMethod]
    public void A_build_choice_no_build_has_is_never_read_as_the_default() =>
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RouteSettings { OptiScalerBuild = (OptiScalerBuildKey)99 }.OptiScaler);

    [TestMethod]
    [DataRow(OwnFrameGeneration.Sm86, "sm86")]
    [DataRow(OwnFrameGeneration.Sm86Winmm, "sm86-winmm")]
    [DataRow(OwnFrameGeneration.Enabler, "enabler")]
    public void The_stored_copy_of_own_files_sits_under_the_sets_record_name(OwnFrameGeneration files, string folder) => Assert.AreEqual(folder, files.StoreFolder());

    [TestMethod]
    [DataRow("sm86", OwnFrameGeneration.Sm86)]
    [DataRow("SM86-Winmm", OwnFrameGeneration.Sm86Winmm)]
    [DataRow("enabler", OwnFrameGeneration.Enabler)]
    public void A_set_is_named_by_its_store_folder_in_any_case(string name, OwnFrameGeneration files)
    {
        Assert.IsTrue(SettingNames.TryParse(name, out OwnFrameGeneration named));
        Assert.AreEqual(files, named);
    }

    [TestMethod]
    [DataRow("sm86-mine")]
    [DataRow("Sm86Winmm")]
    [DataRow("")]
    [DataRow(null)]
    public void A_name_no_set_has_names_none(string? name) => Assert.IsFalse(SettingNames.TryParse(name, out OwnFrameGeneration _));

    [TestMethod]
    [DataRow("wilsjo2-mfg", OptiScalerBuildKey.Wilsjo2Mfg)]
    [DataRow("Janblade", OptiScalerBuildKey.Janblade)]
    [DataRow("y4my4my4m", OptiScalerBuildKey.Y4my4my4m)]
    public void A_build_is_named_by_its_key_in_any_case(string key, OptiScalerBuildKey build)
    {
        Assert.IsTrue(SettingNames.TryParse(key, out OptiScalerBuildKey named));
        Assert.AreEqual(build, named);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Wilsjo2Mfg")]
    [DataRow("nightly")]
    [DataRow(null)]
    public void The_default_build_and_unknown_keys_name_no_build_choice(string? key) => Assert.IsFalse(SettingNames.TryParse(key, out OptiScalerBuildKey _));

    [TestMethod]
    public void A_set_is_stored_only_when_every_one_of_its_files_is_in_the_store()
    {
        using var data = GameTree.Of(TreeFile.Bytes(@"own-fg\sm86\version.dll", GameFolders.Dll()), TreeFile.Text(@"own-fg\sm86\dlssg_sm86.ini", "[dlssg]\r\n"), TreeFile.Bytes(@"own-fg\sm86-winmm\winmm.dll", GameFolders.Dll()));
        string store = SettingNames.OwnFrameGenerationStore(data.Root);

        Assert.AreEqual(data.PathOf("own-fg"), store);
        Assert.IsTrue(OwnFrameGeneration.Sm86.IsStoredIn(store));
        Assert.IsFalse(OwnFrameGeneration.Sm86Winmm.IsStoredIn(store), "its ini is missing");
        Assert.IsFalse(OwnFrameGeneration.Enabler.IsStoredIn(store));
    }

    [TestMethod]
    [DataRow(OpticalFlowGrid.Off, 0)]
    [DataRow(OpticalFlowGrid.Finest, 1)]
    [DataRow(OpticalFlowGrid.Balanced, 2)]
    [DataRow(OpticalFlowGrid.Coarse, 4)]
    public void Each_optical_flow_grid_is_the_number_the_bridge_reads(OpticalFlowGrid grid, int number) => Assert.AreEqual(number, grid.Number());

    [TestMethod]
    [DataRow(OpticalFlowLevel.Fast, 20)]
    [DataRow(OpticalFlowLevel.Medium, 10)]
    [DataRow(OpticalFlowLevel.Slow, 5)]
    public void Each_optical_flow_level_is_the_number_the_bridge_reads(OpticalFlowLevel level, int number) => Assert.AreEqual(number, level.Number());

    [TestMethod]
    [DataRow(FeederHdr.Auto, -1)]
    [DataRow(FeederHdr.Sdr, 0)]
    [DataRow(FeederHdr.Hdr, 1)]
    public void Each_hdr_choice_is_the_number_the_feeder_reads(FeederHdr hdr, int number) => Assert.AreEqual(number, hdr.Number());

    [TestMethod]
    public void An_optical_flow_value_no_choice_stands_for_has_no_number()
    {
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ((OpticalFlowGrid)99).Number());
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ((OpticalFlowLevel)99).Number());
    }
}
