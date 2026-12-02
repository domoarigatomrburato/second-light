using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Install;
using SecondLight.Core.Records;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The record read in two parts (install.md, "Reading it"): what uninstall needs strictly, the replay (the route, the choices,
/// the game's bitness, API and kind) leniently. A replay that no longer reads leaves the record readable, its replay unknown
/// with the reason; it is kept as found and written back unchanged.
/// </summary>
[TestClass]
public sealed class RecordReplayTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow("route", "\"warp\"", "the route", DisplayName = "a route this version does not know")]
    [DataRow("route", "\"opti-scaler\"", "the route", DisplayName = "a route misspelled")]
    [DataRow("route", "3", "the route", DisplayName = "a route as a number")]
    [DataRow("choices", "[]", "the choices", DisplayName = "choices that are not an object")]
    [DataRow("choices", /*lang=json,strict*/ "{ \"motionProvider\": \"warp-drive\" }", "the choices", DisplayName = "a setting's value this version does not know")]
    [DataRow("game.bitness", "\"bits128\"", "the game's bitness", DisplayName = "a bitness this version does not know")]
    [DataRow("game.api", "\"dx13\"", "the game's API", DisplayName = "an API this version does not know")]
    [DataRow("game.kind", "\"floppy\"", "the game's kind", DisplayName = "a game source this version does not know")]
    [DataRow("game.api", "null", "the game's API", DisplayName = "an API that is null")]
    public async Task A_replay_value_that_no_longer_reads_leaves_the_record_readable_with_its_replay_unknown(string key, string json, string reason)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), record => Parent(record, key)[Leaf(key)] = JsonNode.Parse(json));

        await bed.AssertReplayUnknownAsync(InstallState.Installed, reason, Ct);
    }

    [TestMethod]
    [DataRow("route", "the route")]
    [DataRow("choices", "the choices")]
    [DataRow("game.bitness", "the game's bitness")]
    [DataRow("game.api", "the game's API")]
    [DataRow("game.kind", "the game's kind")]
    public async Task A_replay_value_missing_leaves_the_record_readable_with_its_replay_unknown(string key, string reason)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), record => Parent(record, key).Remove(Leaf(key)));

        await bed.AssertReplayUnknownAsync(InstallState.Installed, reason, Ct);
    }

    [TestMethod]
    [DataRow(RecordState.Installing, InstallState.Installing)]
    [DataRow(RecordState.Removing, InstallState.Removing)]
    public async Task A_record_with_its_replay_unknown_reads_in_the_state_it_was_written_in(RecordState state, InstallState expected)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install() with { State = state }, record => record["route"] = "warp");

        await bed.AssertReplayUnknownAsync(expected, "the route", Ct);
    }

    [TestMethod]
    [DataRow("entries", null, DisplayName = "entries missing")]
    [DataRow("entries", /*lang=json,strict*/ "[{\"path\": null, \"class\": \"component\", \"state\": \"written\", \"written\": null, \"original\": null}]", DisplayName = "an entry without a path")]
    [DataRow("game", /*lang=json,strict*/ "{ \"api\": \"dx12\" }", DisplayName = "a game without its executables")]
    public async Task A_record_with_its_replay_unknown_and_its_strict_part_damaged_is_the_wrong_shape(string key, string? json)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install("", Recorded.Ours("dxgi.dll")), record =>
        {
            record["route"] = "warp";
            record["choices"]!["motionProvider"] = "warp-drive";
            if (json is null)
            {
                _ = record.Remove(key);
            }
            else
            {
                record[key] = JsonNode.Parse(json);
            }
        });

        await bed.AssertUnreadableAsync(RecordProblem.WrongShape, Ct);
    }

    [TestMethod]
    public async Task An_unknown_replay_is_logged_once_with_the_reason()
    {
        using RecordBed bed = new();
        bed.PlantEdited(Recorded.Install(), record =>
        {
            record["route"] = "warp";
            record["choices"]!["motionProvider"] = "warp-drive";
        });

        FakeLogger log = ReadTwice(await bed.RecordAsync(Ct), bed.Tree.Root);

        Assert.AreEqual(1, log.Collector.Count);
        Assert.Contains("the route cannot be read", log.LatestRecord.Message);
        Assert.Contains("the choices cannot be read", log.LatestRecord.Message);
        Assert.Contains(bed.Tree.Root, log.LatestRecord.Message);
    }

    // The record's replay read into types twice, logging to a new logger.
    private static FakeLogger ReadTwice(InstallRecord record, string folder)
    {
        FakeLogger log = new();
        _ = InstallReplay.Read(record, folder, log);
        _ = InstallReplay.Read(record, folder, log);
        return log;
    }

    // The object holding key: the record, or its game for "game.x".
    private static JsonObject Parent(JsonObject record, string key) => key.StartsWith("game.", StringComparison.Ordinal) ? record["game"]!.AsObject() : record;

    private static string Leaf(string key) => key.Split('.')[^1];
}
