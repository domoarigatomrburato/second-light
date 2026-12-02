using System.Text.Json.Nodes;
using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A record with no DLSS 5 install (install.md, "A record with no DLSS 5 install"): the replay's five values all absent, as the
/// DLSS update alone writes it. It reads as "none", beside known and unknown; the folder is not installed for the game's view
/// and the version check; a route install over it is a fresh install that keeps the update's entries.
/// </summary>
[TestClass]
public sealed class NoDlss5RecordTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    /// <summary>The record the DLSS update alone writes: an entry of its layer, no replay.</summary>
    internal static InstallRecord UpdateOnly => Recorded.Install("", Recorded.Ours("nvngx_dlss.dll") with { Layer = RecordLayer.DlssUpdate }) with
    {
        Route = null,
        Choices = null,
        Game = new RecordedGame(["Game.exe"]),
    };

    [TestMethod]
    public async Task A_record_with_none_of_the_five_replay_values_holds_no_DLSS_5_install()
    {
        using RecordBed bed = new();
        Recorded.Plant(bed.Tree.Root, UpdateOnly);

        RecordedInstall found = await bed.FoundAsync("", Ct);

        ReplayRead read = InstallReplay.Read(found.Record!);
        Assert.IsTrue(read is { None: true, Known: null, Unknown: null });
        Assert.IsFalse(InstallReplay.IsUnknown(found));
        Assert.IsNull(InstallReplay.UnknownBeneath(found));
        Assert.IsFalse(InstallReplay.HoldsDlss5(found));
        Assert.AreEqual(InstallState.Installed, found.State);
    }

    [TestMethod]
    public async Task A_record_with_its_five_replay_values_holds_a_DLSS_5_install_it_knows()
    {
        using RecordBed bed = new();
        Recorded.Plant(bed.Tree.Root, Recorded.Install());

        RecordedInstall found = await bed.FoundAsync("", Ct);

        Assert.IsTrue(InstallReplay.Read(found.Record!) is { None: false, Known: not null, Unknown: null });
        Assert.IsTrue(InstallReplay.HoldsDlss5(found));
    }

    [TestMethod]
    [DataRow("route", DisplayName = "the route alone")]
    [DataRow("game.kind", DisplayName = "the game's kind alone")]
    public async Task A_record_with_some_replay_values_absent_stays_unknown(string kept)
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), record => RemoveAllBut(record, kept));

        RecordedInstall found = await bed.FoundAsync("", Ct);
        Assert.IsTrue(InstallReplay.Read(found.Record!) is { None: false, Unknown: not null });
        Assert.IsTrue(InstallReplay.IsUnknown(found));
        Assert.IsTrue(InstallReplay.HoldsDlss5(found));
    }

    [TestMethod]
    public async Task A_record_with_every_replay_value_null_stays_unknown()
    {
        using RecordBed bed = new();

        bed.PlantEdited(Recorded.Install(), RecordReplays.Nulled);

        RecordedInstall found = await bed.FoundAsync("", Ct);
        Assert.IsTrue(InstallReplay.Read(found.Record!) is { None: false, Unknown: not null });
        Assert.IsTrue(InstallReplay.IsUnknown(found));
    }

    [TestMethod]
    public async Task The_game_view_of_a_folder_holding_only_the_update_is_not_installed()
    {
        using ServiceBed bed = new(testContext, TreeFile.Bytes("nvngx_dlss.dll", GameFolders.Dll("NVIDIA's newest")));
        Recorded.Plant(bed.Root, UpdateOnly);

        GameView view = await bed.ReadAsync(Ct);

        Assert.IsFalse(view.Installed);
    }

    [TestMethod]
    public async Task The_version_check_of_a_folder_holding_only_the_update_finds_no_record_to_check()
    {
        using VersionBed bed = new(testContext);
        string game = bed.Game(UpdateOnly);

        GameVersions checkedGame = await bed.CheckOneAsync(game);

        Assert.IsTrue(checkedGame is { Outcome: VersionCheckOutcome.NoRecord, Components.Count: 0, Files.Count: 0, UpdateCount: 0 });
        Assert.IsTrue(bed.NothingAsked);
        bed.AssertUnchanged();
    }

    // Takes every replay value out of the record's JSON but the one at kept.
    private static void RemoveAllBut(JsonObject record, string kept)
    {
        foreach (string key in RecordReplays.Keys.Where(key => key != kept))
        {
            (JsonObject holder, string name) = RecordReplays.At(record, key);
            _ = holder.Remove(name);
        }
    }
}
