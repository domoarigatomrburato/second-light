using System.Text.Json.Nodes;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The settings an install read, as its record keeps them: enums by name, numbers refused, read by install into settings. Settings
/// this version cannot read leave the record readable, its replay unknown.
/// </summary>
[TestClass]
public sealed class RecordChoicesTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Every_setting_comes_back_as_it_was_saved()
    {
        using RecordBed bed = new();

        await bed.SaveAsync(Recorded.Replay(choices: FullChoices.Value).Onto(Recorded.Install()), Ct);

        Assert.AreEqual(FullChoices.Value, (await Recorded.ReplayAsync(bed.Tree.Root, Ct))?.Choices);
    }

    [TestMethod]
    public async Task Settings_are_named_as_people_read_them()
    {
        using RecordBed bed = new();

        await bed.SaveAsync(Recorded.Replay(choices: FullChoices.Value).Onto(Recorded.Install()), Ct);
        JsonObject choices = bed.OnDisk()["choices"]!.AsObject();

        Assert.AreEqual("wilsjo2-mfg", (string?)choices["optiScalerBuild"]);
        Assert.AreEqual("built-in", (string?)choices["motionProvider"]);
        Assert.AreEqual("sm86-dbghelp", (string?)choices["ownFrameGeneration"]);
        Assert.AreEqual("d3d12", (string?)choices["reShadeLoadsAs"]);
        Assert.AreEqual("preset2", (string?)choices["optiScalerPreset"]);
        Assert.AreEqual("exact-tag", (string?)choices["feederBuild"]!["pick"]);
        Assert.AreEqual("v2.0.0", (string?)choices["feederBuild"]!["tag"]);
    }

    [TestMethod]
    public async Task Quantmotion_round_trips_by_name_so_the_install_can_refuse_it()
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), json => json["choices"]!["motionProvider"] = "quant-motion");

        Assert.AreEqual(MotionProvider.QuantMotion, (await Recorded.ReplayAsync(bed.Tree.Root, Ct))!.Choices.MotionProvider);
    }

    [TestMethod]
    [DataRow("motionProvider", "4", DisplayName = "provider 4 as a number")]
    [DataRow("feederHdr", "1", DisplayName = "an enum as a number")]
    [DataRow("optiScalerBuild", "\"pocket\"", DisplayName = "a build no one has")]
    [DataRow("keepGameDlss", "null", DisplayName = "null for a box")]
    [DataRow("feederBuild", /*lang=json,strict*/ "{ \"pick\": \"exact-tag\", \"tag\": null }", DisplayName = "an exact pick without its tag")]
    [DataRow("feederBuild", /*lang=json,strict*/ "{ \"pick\": \"newest-release\", \"tag\": \"v1\" }", DisplayName = "a newest pick with a tag")]
    [DataRow("modelResolution", "20", DisplayName = "a model resolution below 25")]
    [DataRow("modelResolution", "72", DisplayName = "a model resolution off the steps of 5")]
    [DataRow("overlayKey", "256", DisplayName = "an overlay key no Windows key has")]
    [DataRow("ofaGrid", "4", DisplayName = "an optical-flow grid as the bridge's number")]
    [DataRow("ofaPerf", "\"glacial\"", DisplayName = "an optical-flow level the bridge does not have")]
    public async Task A_setting_of_the_wrong_shape_leaves_the_record_readable_with_its_replay_unknown(string key, string json)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), record => record["choices"]![key] = JsonNode.Parse(json));

        await bed.AssertReplayUnknownAsync(InstallState.Installed, "the choices", Ct);
    }

    [TestMethod]
    public async Task A_setting_the_record_does_not_hold_reads_as_its_default()
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), json => json["choices"] = new JsonObject());

        Assert.AreEqual(RouteSettings.Default, (await Recorded.ReplayAsync(bed.Tree.Root, Ct))?.Choices);
    }
}
