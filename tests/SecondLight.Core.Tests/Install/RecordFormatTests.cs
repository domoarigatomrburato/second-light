using System.Text.Json;
using System.Text.Json.Nodes;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// The replay kept as found (install.md, "Reading it"): a record whose replay no longer reads is written back with its replay's
/// JSON unchanged; a record in format 1 as written before the replay was read leniently reads, and this version writes it the
/// same, byte for byte; an unknown replay is logged once, with the reason.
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

    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    private static readonly string[] _replayKeys = ["route", "choices", "game.bitness", "game.api", "game.kind"];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_record_with_its_replay_unknown_saved_again_keeps_the_replay_as_it_was_found()
    {
        using RecordBed bed = new();
        string found = UnknownReplay();
        bed.PlantRaw(found);

        // An uninstall's progress save: the state changes, every entry is kept.
        await bed.SaveAsync(await bed.RecordAsync(Ct) with { State = RecordState.Removing }, Ct);

        string saved = await File.ReadAllTextAsync(bed.RecordPath(), Ct);
        foreach (string key in _replayKeys)
        {
            Assert.AreEqual(RawText(found, key), RawText(saved, key), key);
        }

        Assert.AreEqual(found.Replace("\"state\": \"installed\"", "\"state\": \"removing\"", StringComparison.Ordinal), saved, "the whole record, but its state");
    }

    [TestMethod]
    public async Task A_record_in_the_format_written_before_the_replay_was_read_leniently_reads_with_its_replay_known()
    {
        using RecordBed bed = new();
        bed.PlantRaw(MainRecord);

        Assert.AreEqual(InstallState.Installed, (await bed.FoundAsync("", Ct)).State);
        Assert.AreEqual("dxgi.dll|nvngx_dlss.dll", await bed.EntryPathsAsync("", Ct));
        Assert.AreEqual(Recorded.Replay(RouteId.OptiScaler, FullChoices.Value), await bed.ReplayAsync(Ct));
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

    // An installed record in the writer's own layout whose route, a setting and the game's bitness this version does not know.
    private static string UnknownReplay()
    {
        JsonObject planted = JsonSerializer.SerializeToNode(Recorded.Install("", Recorded.Ours("dxgi.dll")), RecordJsonContext.Default.InstallRecord)!.AsObject();
        planted["route"] = "warp";
        planted["choices"]!["motionProvider"] = "warp-drive";
        planted["game"]!["bitness"] = "bits128";
        return planted.ToJsonString(_indented);
    }

    // The JSON text of key's value in the record text, exactly as it stands there.
    private static string RawText(string record, string key)
    {
        using var document = JsonDocument.Parse(record);
        JsonElement value = document.RootElement;
        foreach (string part in key.Split('.'))
        {
            value = value.GetProperty(part);
        }

        return value.GetRawText();
    }
}
