using System.Text.Json.Nodes;
using SecondLight.Core.State;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.State;

/// <summary>The settings on the per-game store's rules: a newer, locked or damaged file, a failed write and another writer never cost a setting.</summary>
[TestClass]
public sealed class SettingsTroubleTests(TestContext testContext)
{
    private CancellationToken Cancellation => testContext.CancellationToken;

    [TestMethod]
    public void A_damaged_file_is_moved_aside_read_as_defaults_and_said_once()
    {
        using SettingsBed bed = new();
        bed.Plant("{not json");

        Assert.IsEmpty(bed.Held());
        Assert.IsEmpty(bed.Held());

        Assert.AreEqual("{not json", File.ReadAllText(bed.File + ".corrupt"));
        Assert.IsFalse(File.Exists(bed.File));
        Assert.AreEqual(new StoreNotice(StoreNoticeKind.Damaged, bed.File, "Your settings could not be read, so the tool starts from its defaults. The damaged file is kept as settings.json.corrupt in the tool's folder."), bed.Notice());
    }

    [TestMethod]
    public void A_newer_versions_file_is_read_and_never_written()
    {
        using SettingsBed bed = new();
        string newer = new JsonObject { ["schema"] = 2, ["dlss_hold"] = new JsonArray(bed.Folder("Alpha")), ["shape"] = "v2" }.ToJsonString();
        bed.Plant(newer);

        bed.Hold(Cancellation, "Bravo");

        Assert.AreEqual(newer, File.ReadAllText(bed.File));
        CollectionAssert.AreEqual(new[] { bed.Game("Alpha").Folder, bed.Game("Bravo").Folder }, bed.Held(), "the change kept in memory");
        Assert.AreEqual(
            new StoreNotice(StoreNoticeKind.NewerVersion, bed.File, "Your settings were saved by a newer version of Second Light. This version reads what it can and saves nothing to them; update the tool to keep a change."),
            bed.Notice());
    }

    [TestMethod]
    public void A_full_drive_keeps_the_change_in_memory_and_says_so_once()
    {
        using SettingsBed bed = new();
        bed.Seams.DriveFull = true;

        bed.Hold(Cancellation, "Alpha", "Bravo");

        Assert.IsFalse(File.Exists(bed.File));
        Assert.HasCount(2, bed.Held());
        StoreNotice notice = bed.Notice();
        Assert.AreEqual(StoreNoticeKind.DiskFull, notice.Kind);
        StringAssert.StartsWith(notice.Text, "The drive is full, so your settings could not be saved.", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_mutex_that_cannot_be_opened_keeps_the_change_and_says_it_was_not_saved()
    {
        using SettingsBed bed = new();
        bed.Seams.MutexRefused = true;

        bed.Hold(Cancellation, "Alpha");

        Assert.IsTrue(bed.Store.DlssHold().Contains(bed.Game("Alpha")));
        StoreNotice notice = bed.Notice();
        Assert.AreEqual(StoreNoticeKind.NotSaved, notice.Kind);
        StringAssert.StartsWith(notice.Text, "Your settings could not be saved", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_file_locked_for_a_while_is_not_written_and_said_once()
    {
        using SettingsBed bed = new();
        bed.Hold(Cancellation, "Alpha");
        string written = File.ReadAllText(bed.File);

        using (new FileStream(bed.File, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            bed.Hold(Cancellation, "Bravo");

            Assert.HasCount(2, bed.Held(), "the last good copy, with the change");
        }

        Assert.AreEqual(written, File.ReadAllText(bed.File));
        StoreNotice notice = bed.Notice();
        Assert.AreEqual(StoreNoticeKind.Unreadable, notice.Kind);
        StringAssert.StartsWith(notice.Text, "Your settings are locked by another program.", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_write_waits_for_the_writer_holding_the_file_then_keeps_what_it_wrote()
    {
        using SettingsBed bed = new();
        using ManualResetEventSlim waiting = new();
        bed.Seams.Opening = waiting.Set;
        Task writer;
        using (HeldMutex.Take(bed.MutexName))
        {
            writer = Task.Run(() => bed.Hold(Cancellation, "Alpha"), Cancellation);
            waiting.Wait(Cancellation);
            Assert.IsFalse(writer.IsCompleted, "waiting");

            // The holder writes, as another process does inside the lock.
            bed.PlantHold(bed.Folder("Bravo"));
        }

        await writer;
        CollectionAssert.AreEqual(new[] { bed.Game("Bravo").Folder, bed.Game("Alpha").Folder }, bed.Held(), "the holder's change kept");
    }

    [TestMethod]
    public async Task A_writer_waiting_for_the_file_is_stopped_by_its_token()
    {
        using SettingsBed bed = new();
        using CancellationTokenSource impatient = new();
        using var held = HeldMutex.Take(bed.MutexName);
        using ManualResetEventSlim waiting = new();
        bed.Seams.Opening = waiting.Set;

        var writer = Task.Run(() => bed.Hold(impatient.Token, "Alpha"), Cancellation);
        waiting.Wait(Cancellation);
        await impatient.CancelAsync();

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => writer);
        Assert.IsFalse(File.Exists(bed.File));
    }
}
