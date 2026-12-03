using System.Text.Json.Nodes;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.State;

/// <summary>
/// The person's settings (platform.md, "Settings and the per-game state store") and their one typed key so far: <c>dlss_hold</c>,
/// the game folders marked "keep its own" (dlss-updates.md), each compared as a game's identity and read leniently.
/// </summary>
[TestClass]
public sealed class SettingsStoreTests(TestContext testContext)
{
    private CancellationToken Cancellation => testContext.CancellationToken;

    [TestMethod]
    public void A_missing_file_holds_no_game_and_a_read_writes_nothing()
    {
        using SettingsBed bed = new();

        Assert.IsEmpty(bed.Held());
        Assert.IsFalse(bed.Store.DlssHold().Contains(bed.Game("Alpha")));
        Assert.IsFalse(File.Exists(bed.File));
        Assert.IsEmpty(bed.Notices());
    }

    [TestMethod]
    public void A_game_held_is_written_with_the_schema_read_by_another_store_and_let_go()
    {
        using SettingsBed bed = new();

        bed.Hold(Cancellation, "Alpha", "Bravo", "Alpha");

        Assert.AreEqual(1, (int)bed.OnDisk()["schema"]!);
        Assert.AreEqual(new JsonArray(bed.Game("Alpha").Folder, bed.Game("Bravo").Folder).ToJsonString(), bed.HoldOnDisk(), "each once");
        Assert.IsTrue(bed.NewStore().DlssHold().Contains(bed.Game("Bravo")));

        bed.NewStore().SetDlssHold(bed.Game("Alpha"), held: false, Cancellation);
        bed.Store.SetDlssHold(bed.Game("Alpha"), held: false, Cancellation);

        CollectionAssert.AreEqual(new[] { bed.Game("Bravo").Folder }, bed.Held());
    }

    [TestMethod]
    public void Keys_this_version_does_not_know_are_kept_on_write()
    {
        using SettingsBed bed = new();
        JsonObject others = new() { ["scan_on_start"] = false, ["window"] = new JsonObject { ["w"] = 1280, ["zoomed"] = true }, ["hidden_games"] = new JsonArray("D:\\Old") };
        bed.Plant(others);

        bed.Hold(Cancellation, "Alpha");

        JsonObject saved = bed.OnDisk();
        foreach ((string key, JsonNode? value) in others)
        {
            Assert.IsTrue(JsonNode.DeepEquals(value, saved[key]), key);
        }
    }

    [TestMethod]
    public void A_hold_of_another_type_reads_as_none_and_a_hold_set_replaces_it()
    {
        using SettingsBed bed = new();
        bed.Plant(new JsonObject { ["dlss_hold"] = bed.Folder("Alpha") });

        Assert.IsEmpty(bed.Held());
        bed.Store.SetDlssHold(bed.Game("Alpha"), held: false, Cancellation);
        bed.Hold(Cancellation, "Bravo");

        CollectionAssert.AreEqual(new[] { bed.Game("Bravo").Folder }, bed.Held());
    }

    [TestMethod]
    public void Entries_that_are_no_game_folder_are_ignored_logged_and_kept_as_written()
    {
        using SettingsBed bed = new();
        const string Ignored = """5, null, {}, "", "Games/Alpha", "C\u0000:" """;
        bed.Plant($$"""{"dlss_hold": [{{Ignored}}, {{SettingsBed.Quoted(bed.Folder("Alpha"))}}]}""");

        CollectionAssert.AreEqual(new[] { bed.Game("Alpha").Folder }, bed.Held());
        Assert.HasCount(6, bed.Logged(), "each ignored entry said");
        Assert.AreEqual("settings.json's dlss_hold entry 5 is no game folder: it is ignored", bed.Logged()[^1]);

        bed.Store.SetDlssHold(bed.Game("Alpha"), held: false, Cancellation);
        bed.Hold(Cancellation, "Bravo");

        Assert.AreEqual(JsonNode.Parse($"[{Ignored}, {SettingsBed.Quoted(bed.Game("Bravo").Folder)}]")!.ToJsonString(), bed.HoldOnDisk());
    }

    [TestMethod]
    public void A_folder_held_through_one_spelling_is_held_through_another()
    {
        using SettingsBed bed = new();
        string folder = bed.Folder("Alpha");
        bed.PlantHold(folder + Path.DirectorySeparatorChar);

        Assert.IsTrue(bed.Store.DlssHold().Contains(GameIdentity.Of(folder)), "a trailing separator");
        Assert.IsTrue(bed.Store.DlssHold().Contains(GameIdentity.Of(Path.Join(Path.GetDirectoryName(folder), "ALPHA"))), "another case");
        string link = bed.Folder("Link");
        TestFiles.LinkOrSkip(link, folder);
        Assert.IsTrue(bed.Store.DlssHold().Contains(GameIdentity.Of(link)), "through a link");

        bed.Store.SetDlssHold(GameIdentity.Of(link), held: false, Cancellation);

        Assert.IsEmpty(bed.Held(), "let go through another spelling");
    }
}
