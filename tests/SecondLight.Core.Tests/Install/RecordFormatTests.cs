using System.Text.Json;
using System.Text.Json.Nodes;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The replay kept as found (install.md, "Reading it"): a record whose replay no longer reads is written back with its replay's
/// JSON unchanged; a record in format 1 as written before the replay was read leniently reads, and this version writes it the
/// same, byte for byte.
/// </summary>
[TestClass]
public sealed class RecordFormatTests(TestContext testContext)
{
    // A record as the build before the replay was read leniently wrote it, byte for byte: format 1, which must not change.
    private const string MainRecord = /*lang=json,strict*/ """
        {
          "version": 1,
          "toolVersion": "1.0.0-test",
          "state": "installed",
          "installFolder": "",
          "game": {
            "executables": [
              "Game.exe"
            ],
            "bitness": "bits64",
            "api": "dx12",
            "kind": "steam"
          },
          "route": "optiscaler",
          "choices": {
            "reShadeLoadsAs": "d3d12",
            "optiScalerLoadsAs": "winmm",
            "optiScalerBuild": "wilsjo2-mfg",
            "optiScalerPreset": "preset2",
            "optiScalerStyle": "cinematic",
            "optiScalerPasses": "three",
            "modelResolution": 75,
            "frameGeneration": true,
            "ownFrameGeneration": "sm86-dbghelp",
            "motionProvider": "built-in",
            "feederPreset": "k",
            "feederHdr": "hdr",
            "feederBuild": {
              "pick": "exact-tag",
              "tag": "v2.0.0"
            },
            "helperProcess": true,
            "dxvk": false,
            "renodxLabel": "4.55",
            "renodxFile": "C:\\Mods\\renodx-dlss5.addon64",
            "dlssnrLabel": "310.4.0",
            "dlssLabel": "310.3.0",
            "keepGameDlss": false,
            "rayReconstructionLabel": "310.2.1",
            "multiFrameGeneration": true,
            "overlayKey": 36,
            "ofaGrid": "coarse",
            "ofaPerf": "medium",
            "vrHeadset": true,
            "swapRemixRuntime": true,
            "useNvidiaCard": false
          },
          "components": {
            "optiscaler": "0.7.9"
          },
          "entries": [
            {
              "path": "dxgi.dll",
              "class": "component",
              "state": "written",
              "written": {
                "sha256": "0000000000000000000000000000000000000000000000000000000000000000",
                "size": 0
              },
              "original": null,
              "superseded": null
            },
            {
              "path": "nvngx_dlss.dll",
              "class": "component",
              "state": "written",
              "written": {
                "sha256": "0000000000000000000000000000000000000000000000000000000000000000",
                "size": 0
              },
              "original": {
                "facts": {
                  "sha256": "0000000000000000000000000000000000000000000000000000000000000000",
                  "size": 0
                },
                "lastWriteTimeUtc": "2026-01-02T03:04:05Z",
                "backup": "backup",
                "attributes": "none"
              },
              "superseded": null
            }
          ],
          "configEdits": [],
          "registrations": [],
          "graphicsPreferences": [],
          "createdFolders": [],
          "notes": [],
          "warnings": [],
          "skipped": [],
          "previous": null,
          "releasing": null
        }
        """;

    private CancellationToken Ct => testContext.CancellationToken;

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

    [TestMethod]
    public async Task A_record_in_the_format_written_before_the_replay_was_read_leniently_reads_with_its_replay_known()
    {
        using RecordBed bed = new();
        bed.PlantRaw(MainRecord);

        Assert.AreEqual(InstallState.Installed, (await bed.FoundAsync("", Ct)).State);
        Assert.AreEqual("dxgi.dll|nvngx_dlss.dll", await bed.EntryPathsAsync("", Ct));
        Assert.AreEqual(Recorded.Replay(RouteId.OptiScaler, FullChoices.Value), await Recorded.ReplayAsync(bed.Tree.Root, Ct));
    }

    [TestMethod]
    public void A_record_this_version_writes_is_byte_for_byte_the_format_it_wrote_before()
    {
        InstallRecord record = Recorded.Replay(RouteId.OptiScaler, FullChoices.Value).Onto(Recorded.Install("", Recorded.Ours("dxgi.dll"), Recorded.Swapped("nvngx_dlss.dll"))) with
        {
            Components = new Dictionary<string, string> { ["optiscaler"] = "0.7.9" },
        };

        string written = JsonSerializer.Serialize(record, RecordJsonContext.Default.InstallRecord);

        Assert.AreEqual(MainRecord.ReplaceLineEndings("\n"), written.ReplaceLineEndings("\n"));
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
