using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The configs beside the game: the add-on's switch, OptiScaler's log and model settings, the feeder's work area.</summary>
[TestClass]
public sealed class GameConfigsTests
{
    [TestMethod]
    [DataRow("[RenoDX.DLSS5]\r\nNeuralUplift=1\r\n", nameof(AddonSwitch.On), "1")]
    [DataRow("[renodx.dlss5]\nneuraluplift = true\n", nameof(AddonSwitch.On), "true")]
    [DataRow("[RenoDX.DLSS5]\nNeuralUplift=0\n", nameof(AddonSwitch.Off), "0")]
    [DataRow("[RenoDX.DLSS5]\nNeuralUplift=OFF\n", nameof(AddonSwitch.Off), "OFF")]
    [DataRow("[RenoDX.DLSS5]\nNeuralUplift=\n", nameof(AddonSwitch.Absent), "")]
    [DataRow("[RenoDX.DLSS5]\nOther=1\n", nameof(AddonSwitch.Absent), null)]
    [DataRow("[GENERAL]\nNeuralUplift=1\n", nameof(AddonSwitch.Absent), null)]
    public void The_add_on_s_switch_is_read_from_its_section(string ini, string expected, string? value)
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.ini", ini));

        ReShadeIniFacts? facts = GameConfigs.ReShadeIni(tree.Root).Evidence;

        Assert.AreEqual(new ReShadeIniFacts(LogState.Read, value, OverlaySeen: false), facts);
        Assert.AreEqual(Enum.Parse<AddonSwitch>(expected), facts!.Switch);
    }

    [TestMethod]
    public void An_opened_overlay_is_seen_and_a_missing_ini_is_no_value()
    {
        using var tree = GameTree.Of(TreeFile.Text("ReShade.ini", "[ADDON]\nOverlayCollapsed=1\n"));
        using var empty = new GameTree();

        Assert.IsTrue(GameConfigs.ReShadeIni(tree.Root).Evidence!.OverlaySeen);
        Assert.AreEqual(new ReShadeIniFacts(LogState.Missing, null, OverlaySeen: false), GameConfigs.ReShadeIni(empty.Root).Evidence);
    }

    [TestMethod]
    public void A_config_that_cannot_be_read_is_unreadable_with_no_value()
    {
        using GameTree tree = new GameTree().Folder("ReShade.ini").Folder("OptiScaler.ini").Folder("dlss5-feed.cfg");

        Assert.AreEqual(LogState.Unreadable, GameConfigs.ReShadeIni(tree.Root).Evidence!.State);
        Assert.AreEqual(new OptiScalerIniFacts(LogState.Unreadable, null, null, null), GameConfigs.OptiScalerIni(tree.Root).Evidence);
        Assert.AreEqual(new FeedCfgFacts(LogState.Unreadable, null), GameConfigs.FeedCfg(tree.Root).Evidence);
    }

    [TestMethod]
    public void OptiScaler_s_log_switch_model_switch_and_working_scale_are_read_from_their_sections()
    {
        using var tree = GameTree.Of(TreeFile.Text("OptiScaler.ini", "[Log]\nLogToFile=true\n[DlssNr]\nEnabled=False\nWorkingScale=0,75\n[Other]\nLogToFile=false\n"));

        Assert.AreEqual(new OptiScalerIniFacts(LogState.Read, true, false, 0.75), GameConfigs.OptiScalerIni(tree.Root).Evidence);
    }

    [TestMethod]
    public void OptiScaler_s_values_that_are_not_values_are_none()
    {
        using var tree = GameTree.Of(TreeFile.Text("OptiScaler.ini", "[Log]\nLogToFile=auto\n[DlssNr]\nWorkingScale=1.2.3\nLogToFile=true\n"));
        using var empty = new GameTree();

        Assert.AreEqual(new OptiScalerIniFacts(LogState.Read, null, null, null), GameConfigs.OptiScalerIni(tree.Root).Evidence);
        Assert.AreEqual(new OptiScalerIniFacts(LogState.Missing, null, null, null), GameConfigs.OptiScalerIni(empty.Root).Evidence);
    }

    [TestMethod]
    [DataRow("enabled=1\nwork_resolution=75\n", 75.0)]
    [DataRow("Work_Resolution = 62,5\n", 62.5)]
    [DataRow("work_resolution=1.2.3\n", null)]
    [DataRow("preset=0\n", null)]
    public void The_feeder_s_work_area_is_read_as_a_number(string cfg, double? expected)
    {
        using var tree = GameTree.Of(TreeFile.Text("dlss5-feed.cfg", cfg));

        Assert.AreEqual(new FeedCfgFacts(LogState.Read, expected), GameConfigs.FeedCfg(tree.Root).Evidence);
    }

    [TestMethod]
    public void A_missing_feeder_config_is_no_value()
    {
        using var tree = new GameTree();

        Assert.AreEqual(new FeedCfgFacts(LogState.Missing, null), GameConfigs.FeedCfg(tree.Root).Evidence);
    }
}
