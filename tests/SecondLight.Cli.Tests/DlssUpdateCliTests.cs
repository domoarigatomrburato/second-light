using SecondLight.Core.Tests.DlssUpdates;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Cli.Tests;

/// <summary><c>--dlss-update</c> and <c>--dlss-restore</c> (cli.md, "The DLSS update"): a transcript per line kind, and the exit codes.</summary>
[TestClass]
public sealed class DlssUpdateCliTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    // Runs action on bed's game, Ctrl+C pressed as it first waits for a file in the folder at relative, where nothing may change.
    private async Task<CliResult> CtrlCWhileHeldAsync(UpdateBed bed, string relative, string action)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        bed.Waiting = cancel.Cancel;
        return await bed.DeniedAsync(relative, denied => RunAsync(denied, cancel.Token, denied.Root, action));
    }

    // Runs arguments on bed's game, each run through a new service over the bed.
    private static async Task<CliResult> RunAsync(UpdateBed bed, CancellationToken cancellationToken, params string[] arguments)
    {
        using var cli = CliBed.Over(bed.Service, () => bed.NewService());
        return await cli.RunAsync(cancellationToken, arguments);
    }

    [TestMethod]
    public async Task An_update_prints_NVIDIAs_newest_and_each_file_replaced_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At($"Engine/{Dlss}", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));

        Transcripts.AssertSame("dlss-update", await RunAsync(bed, Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task A_game_with_nothing_to_update_prints_each_skip_and_its_reason_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "310.9.1"));

        Transcripts.AssertSame("dlss-update-current", await RunAsync(bed, Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task An_entry_dropped_by_the_update_is_a_note()
    {
        using UpdateBed bed = new(testContext, At($"A/{Dlss}", "3.7.20"), At($"B/{Dlss}", "3.7.20"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf($"A/{Dlss}"));
        File.Delete(bed.PathOf(Core.Tests.Install.LayerDisk.Backup($"A/{Dlss}")));
        _ = bed.Nvidia.Published("v310.9.16", "310.6.0", NewDlssg, NewDlssd);

        Transcripts.AssertSame("dlss-update-note", await RunAsync(bed, Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task A_game_with_an_anti_cheat_is_refused_with_the_hint_and_updated_with_anticheat_anyway()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac"));

        Transcripts.AssertSame("dlss-update-anticheat", await RunAsync(bed, Ct, bed.Root, "--dlss-update"));
        CliResult anyway = await RunAsync(bed, Ct, bed.Root, "--dlss-update", "--anticheat-anyway");

        Assert.AreEqual(0, anyway.Code, anyway.Error);
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task A_kept_game_is_refused_with_the_hint_and_updated_with_kept_anyway()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        await bed.KeepAsync(kept: true);

        Transcripts.AssertSame("dlss-update-kept", await RunAsync(bed, Ct, bed.Root, "--dlss-update"));
        CliResult anyway = await RunAsync(bed, Ct, bed.Root, "--dlss-update", "--kept-anyway");

        Assert.AreEqual(0, anyway.Code, anyway.Error);
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
    }

    [TestMethod]
    public async Task A_kept_game_with_an_anti_cheat_is_refused_for_the_anti_cheat_first()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac"));
        await bed.KeepAsync(kept: true);

        CliResult keptAnyway = await RunAsync(bed, Ct, bed.Root, "--dlss-update", "--kept-anyway");

        Assert.AreEqual(1, keptAnyway.Code);
        Assert.Contains("hint    : --anticheat-anyway updates it anyway", keptAnyway.Out);
        StringAssert.StartsWith(keptAnyway.Error, "error: Easy Anti-Cheat is installed with this game.", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_refusal_is_an_error_and_exits_1()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        _ = bed.Service.Fakes.Processes.Run(bed.PathOf("Game.exe"));

        CliResult result = await RunAsync(bed, Ct, bed.Root, "--dlss-update");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: Game.exe is running from this game's folder. Close it first - Windows does not let anything replace a file a running program has open.\n", result.Error);
    }

    [TestMethod]
    public async Task Family_given_twice_updates_both_families_and_no_other()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"), At("nvngx_dlssd.dll", "3.7.0"));

        CliResult result = await RunAsync(bed, Ct, bed.Root, "--dlss-update", "--family", "dlss", "--family", "dlssd");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("3.5.0", await bed.VersionAsync("nvngx_dlssg.dll"));
        Assert.AreEqual(NewDlssd, await bed.VersionAsync("nvngx_dlssd.dll"));
        Assert.Contains("Done - 2 runtimes updated.", result.Out);
    }

    [TestMethod]
    public async Task Ctrl_C_during_the_download_exits_130_with_the_game_as_it_was()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        bed.Nvidia.Fetching = _ => cancel.Cancel();
        TreeSnapshot before = bed.Folder();

        CliResult result = await RunAsync(bed, cancel.Token, bed.Root, "--dlss-update");

        Assert.AreEqual(130, result.Code, result.Error);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task Ctrl_C_during_a_restore_says_nothing_was_changed_and_exits_130()
    {
        using UpdateBed bed = new(testContext, At($"A/{Dlss}", "3.7.20"));
        _ = await bed.UpdatedAsync();
        TreeSnapshot before = bed.Folder();

        CliResult result = await CtrlCWhileHeldAsync(bed, "A", "--dlss-restore");

        Transcripts.AssertSame("dlss-restore-cancelled", result);
        before.AssertSame(bed.Folder(), "second-light.json");
    }

    [TestMethod]
    public async Task Ctrl_C_during_a_remove_over_updated_runtimes_says_nothing_was_changed_and_lists_what_is_left()
    {
        using UpdateBed bed = new(testContext, At($"A/{Dlss}", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        await Dlss5Plans.InstallAsync(bed, Ct, "dxgi.dll", "ReShade.ini", "nvngx_dlssnr.dll", Dlss, $"A/{Dlss}", "dlss5-bridge.addon64", "renodx-dlss5.addon64", "dlss5-bridge.cfg");
        _ = await bed.UpdatedAsync();
        TreeSnapshot before = bed.Folder();

        CliResult result = await CtrlCWhileHeldAsync(bed, "A", "--remove");

        Transcripts.AssertSame("remove-updated-cancelled", result);
        before.AssertSame(bed.Folder(), "second-light.json");
    }

    [TestMethod]
    public async Task A_restore_prints_each_entry_taken_back_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("nvngx_dlssg.dll"));

        Transcripts.AssertSame("dlss-restore", await RunAsync(bed, Ct, bed.Root, "--dlss-restore"));
    }

    [TestMethod]
    public async Task A_restore_with_nothing_to_take_back_exits_0()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));

        CliResult result = await RunAsync(bed, Ct, bed.Root, "--dlss-restore");

        Assert.AreEqual(0, result.Code);
        Assert.AreEqual("game    : Game\nnothing : No runtime of this game was updated here, so there is no original to put back.\n", result.Out);
    }
}
