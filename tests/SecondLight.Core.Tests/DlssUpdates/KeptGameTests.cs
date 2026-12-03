using SecondLight.Core.DlssUpdates;
using SecondLight.Core.State;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// "Keep its own" (dlss-updates.md, "Online games and anti-cheat"): the per-game switch in the person's settings, read with the
/// game's runtimes, and the guard that refuses to update a kept game unless the caller allows it, after the anti-cheat's.
/// </summary>
[TestClass]
public sealed class KeptGameTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_game_kept_reads_as_kept_with_its_runtimes_until_the_mark_is_taken_back()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));

        bool before = (await bed.ReadAsync()).Kept;
        await bed.KeepAsync(kept: true);
        GameRuntimeStates kept = await bed.ReadAsync();
        await bed.KeepAsync(kept: false);

        Assert.IsFalse(before);
        Assert.IsTrue(kept.Kept);
        Assert.IsNotEmpty(kept.Files, "with the runtimes");
        Assert.IsFalse((await bed.ReadAsync()).Kept);
    }

    [TestMethod]
    public async Task A_kept_game_is_refused_and_updated_when_allowed()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        await bed.KeepAsync(kept: true);
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome refused = await bed.UpdateAsync();
        before.AssertSame(bed.Folder());
        DlssUpdateOutcome allowed = await bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.Kept] });

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Kept, "Game is kept as it is: you marked it to keep its own DLSS files."), refused.Refusal);
        Assert.IsNull(allowed.Refusal, allowed.Refusal?.Text);
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task The_anti_cheat_is_said_first_when_a_kept_game_ships_one()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac"));
        await bed.KeepAsync(kept: true);

        DlssUpdateOutcome neither = await bed.UpdateAsync();
        DlssUpdateOutcome antiCheatAllowed = await bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.AntiCheat] });
        DlssUpdateOutcome both = await bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.AntiCheat, DlssRefusalKind.Kept] });

        Assert.AreEqual(DlssRefusalKind.AntiCheat, neither.Refusal?.Kind);
        Assert.AreEqual(DlssRefusalKind.Kept, antiCheatAllowed.Refusal?.Kind);
        Assert.IsNull(both.Refusal, both.Refusal?.Text);
    }

    [TestMethod]
    public async Task Restore_original_puts_a_kept_games_own_back()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        _ = await bed.UpdatedAsync();
        await bed.KeepAsync(kept: true);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.IsNull(outcome.Refusal, outcome.Refusal?.Text);
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task An_update_that_allows_a_kept_game_does_not_read_the_settings()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        string settings = Path.Join(bed.Service.Host.DataFolder, SettingsStore.FileName);
        TestFiles.Plant(settings, "not json");

        _ = await bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.Kept] });

        Assert.AreEqual("not json", await File.ReadAllTextAsync(settings, testContext.CancellationToken), "a damaged settings file is not set aside by an update that does not need it");
    }
}
