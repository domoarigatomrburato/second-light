using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Executables;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// Updating one game through the games service (dlss-updates.md, "Update, one game"), over the spec's fixture games: what it
/// replaces, what it refuses and why, and the folder left as it was by every refusal and failure.
/// </summary>
[TestClass]
public sealed class UpdateGameTests(TestContext testContext)
{
    /// <summary>Alpha Unreal's super resolution, under the engine's plugin folder.</summary>
    internal const string AlphaDlss = "Engine/Plugins/Runtime/Nvidia/DLSS/Binaries/ThirdParty/Win64/nvngx_dlss.dll";

    /// <summary>Alpha Unreal's frame generation, beside the executable.</summary>
    internal const string AlphaDlssg = "nvngx_dlssg.dll";

    internal static TreeFile[] Alpha => [At(AlphaDlss, "3.7.20"), At(AlphaDlssg, "3.5.0")];

    [TestMethod]
    public async Task Alpha_Unreal_has_both_runtimes_replaced_and_the_games_own_kept_beside_each()
    {
        using UpdateBed bed = new(testContext, Alpha);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual($"SuperResolution {AlphaDlss} 3.7.20 -> 310.4.0 backed up|FrameGeneration {AlphaDlssg} 3.5.0 -> 310.5.2 backed up", outcome.Replaced());
        Assert.AreEqual(NewDlss, await bed.VersionAsync(AlphaDlss));
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Install.LayerDisk.Backup(AlphaDlss)));
        Assert.AreEqual("3.5.0", await bed.VersionAsync(Install.LayerDisk.Backup(AlphaDlssg)));
        Assert.AreEqual($"{AlphaDlss} update|{AlphaDlssg} update", await bed.LayersAsync());
        Assert.AreEqual("v310.9.1", outcome.Newest?.Tag);
    }

    [TestMethod]
    public async Task Bravo_Current_has_nothing_to_do_and_says_each_files_reason()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "310.9.1"));
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.Nothing, outcome.Refusal?.Kind);
        Assert.AreEqual("nvngx_dlss.dll 310.9.1 is current", outcome.Skipped());
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task Charlie_Online_is_refused_for_its_anti_cheat_then_updated_when_allowed()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac"));
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome refused = await bed.UpdateAsync();
        before.AssertSame(bed.Folder());
        DlssUpdateOutcome allowed = await bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.AntiCheat] });

        Assert.AreEqual(DlssRefusalKind.AntiCheat, refused.Refusal?.Kind);
        StringAssert.StartsWith(refused.Refusal!.Text, "Easy Anti-Cheat is installed with this game.", StringComparison.Ordinal);
        Assert.IsNull(allowed.Refusal, allowed.Refusal?.Text);
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task Allowing_a_refusal_other_than_an_anti_cheat_or_a_kept_game_is_an_error_and_writes_nothing()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        TreeSnapshot before = bed.Folder();

        _ = await Assert.ThrowsExactlyAsync<ArgumentException>(() => bed.UpdateAsync(new() { Allowed = [DlssRefusalKind.Running] }));

        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_folder_the_anti_cheat_scan_cannot_read_counts_as_an_anti_cheat()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), TreeFile.Text("Locked/readme.txt", "locked away"));
        Access.Deny(bed.PathOf("Locked"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.AntiCheat, outcome.Refusal?.Kind);
        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task Delta_Running_is_refused_and_nothing_is_written()
    {
        using UpdateBed bed = new(testContext, Alpha);
        _ = bed.Service.Fakes.Processes.Run(bed.PathOf("Game.exe"));
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.Running, outcome.Refusal?.Kind);
        Assert.AreEqual("Game.exe is running from this game's folder. Close it first - Windows does not let anything replace a file a running program has open.", outcome.Refusal?.Text);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task Echo_32_bit_is_never_offered()
    {
        using UpdateBed bed = new(testContext, Game32, At(Dlss, "3.7.20"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(Bitness.Bits32, (await bed.GameAsync()).Bitness);
        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.NotX64, "Only 64-bit games are offered: NVIDIA publishes these runtimes for 64-bit Windows."), outcome.Refusal);
    }

    [TestMethod]
    public async Task A_game_with_no_executable_is_refused_as_such()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        File.Delete(bed.PathOf("Game.exe"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.ArchitectureUnknown, "No game executable found."), outcome.Refusal);
    }

    [TestMethod]
    public async Task A_game_whose_architecture_cannot_be_read_is_refused_as_such()
    {
        using UpdateBed bed = new(testContext, TreeFile.Text("Game.exe", "not a program"), At(Dlss, "3.7.20"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.IsNull((await bed.GameAsync()).Bitness);
        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.ArchitectureUnknown, "Could not read the architecture."), outcome.Refusal);
    }

    [TestMethod]
    public async Task Golf_Storage_has_both_copies_of_one_build_replaced_in_one_transaction()
    {
        using UpdateBed bed = new(testContext, At("Engine/Binaries/Win64/nvngx_dlss.dll", "3.7.20"), At("Storage/nvngx_dlss.dll", "3.7.20"));

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("SuperResolution Engine/Binaries/Win64/nvngx_dlss.dll 3.7.20 -> 310.4.0 backed up|SuperResolution Storage/nvngx_dlss.dll 3.7.20 -> 310.4.0 backed up", outcome.Replaced());
        Assert.AreEqual("Engine/Binaries/Win64/nvngx_dlss.dll update|Storage/nvngx_dlss.dll update", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task Hotel_Installed_skips_the_file_the_DLSS_5_install_swapped_and_updates_the_rest()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        await Dlss5Plans.InstallAsync(bed, testContext.CancellationToken, Dlss);

        DlssUpdateOutcome outcome = await bed.UpdatedAsync();

        Assert.AreEqual("nvngx_dlss.dll set by the DLSS 5 install - change it in the game's settings", outcome.Skipped());
        Assert.AreEqual("FrameGeneration nvngx_dlssg.dll 3.5.0 -> 310.5.2 backed up", outcome.Replaced());
    }

    [TestMethod]
    public async Task Lima_Partial_rolls_the_first_runtime_back_when_the_second_is_refused()
    {
        using UpdateBed bed = new(testContext, At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlssg.dll", "3.5.0"));
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.DeniedAsync("B", denied => denied.UpdateAsync());

        AssertRolledBack(outcome);
        before.AssertSame(bed.Folder());
    }

    // A refused change: the game rolled back whole and the refusal says so.
    private static void AssertRolledBack(DlssUpdateOutcome outcome)
    {
        Assert.IsTrue(outcome.Refusal is { Kind: DlssRefusalKind.ReadOnly or DlssRefusalKind.Held }, $"{outcome.Refusal} {outcome.Skipped()}");
        StringAssert.Contains(outcome.Refusal.Text, "Nothing was changed", StringComparison.Ordinal);
        Assert.IsEmpty(outcome.Replaced);
    }
}
