using System.Text.Json.Nodes;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Records;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The replay kept as found (install.md, "Reading it"): a record whose replay no longer reads is written back with its replay's
/// JSON unchanged; and a new record's replay is written as format 1 has always written it.
/// </summary>
[TestClass]
public sealed class RecordFormatTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_new_record_holding_every_choice_is_written_byte_for_byte_as_format_1_wrote_it()
    {
        using RecordBed bed = new();
        InstallRecord record = Recorded.Replay(RouteId.OptiScaler, FullChoices.Value).Onto(Recorded.Install("", Recorded.Ours("dxgi.dll"), Recorded.Swapped("nvngx_dlss.dll"))) with
        {
            Components = new Dictionary<string, string> { ["optiscaler"] = "0.7.9" },
        };

        await bed.SaveAsync(record, Ct);

        Assert.AreEqual(
            Format1Case.Named("installed-optiscaler-all-choices").RecordText.ReplaceLineEndings("\n"),
            (await File.ReadAllTextAsync(bed.RecordPath(), Ct)).ReplaceLineEndings("\n"));
    }

    [TestMethod]
    public async Task A_record_with_its_replay_unknown_saved_again_keeps_the_replay_as_it_was_found()
    {
        using RecordBed bed = new();
        bed.PlantEdited(Recorded.Install("", Recorded.Ours("dxgi.dll")), RecordReplays.Unknown, indented: true);
        string found = await File.ReadAllTextAsync(bed.RecordPath(), Ct);

        // An uninstall's progress save: the state changes, every entry is kept.
        await bed.SaveAsync(await bed.RecordAsync(Ct) with { State = RecordState.Removing }, Ct);

        string saved = await File.ReadAllTextAsync(bed.RecordPath(), Ct);
        SameReplay(found, saved);
        Assert.AreEqual(found.Replace("\"state\": \"installed\"", "\"state\": \"removing\"", StringComparison.Ordinal), saved, "the whole record, but its state");
    }

    [TestMethod]
    public async Task A_record_whose_replay_values_are_null_saved_again_keeps_them_null()
    {
        using RecordBed bed = new();
        bed.PlantEdited(Recorded.Install("", Recorded.Ours("dxgi.dll")), RecordReplays.Nulled, indented: true);
        string found = await File.ReadAllTextAsync(bed.RecordPath(), Ct);

        await bed.SaveAsync(await bed.RecordAsync(Ct) with { State = RecordState.Removing }, Ct);

        string saved = await File.ReadAllTextAsync(bed.RecordPath(), Ct);
        Assert.AreEqual(found.Replace("\"state\": \"installed\"", "\"state\": \"removing\"", StringComparison.Ordinal), saved, "the whole record, but its state");
    }

    // Each of the replay's values the same in both records' text.
    private static void SameReplay(string found, string saved)
    {
        JsonObject before = JsonNode.Parse(found)!.AsObject();
        JsonObject after = JsonNode.Parse(saved)!.AsObject();
        foreach (string key in RecordReplays.Keys)
        {
            (JsonObject was, string name) = RecordReplays.At(before, key);
            Assert.IsTrue(JsonNode.DeepEquals(was[name], RecordReplays.At(after, key).Holder[name]), key);
        }
    }
}
