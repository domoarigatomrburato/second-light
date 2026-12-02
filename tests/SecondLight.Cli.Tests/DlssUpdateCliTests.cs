using SecondLight.Core.Tests.DlssUpdates;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Cli.Tests;

/// <summary><c>--dlss-update</c> and <c>--dlss-restore</c> (cli.md, "The DLSS update"): a transcript per line kind, and the exit codes.</summary>
[TestClass]
public sealed class DlssUpdateCliTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_update_prints_NVIDIAs_newest_and_each_file_replaced_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At("Engine/nvngx_dlss.dll", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));

        Transcripts.AssertSame("dlss-update", await bed.RunAsync(Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task A_game_with_nothing_to_update_prints_each_skip_and_its_reason_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "310.9.1"));

        Transcripts.AssertSame("dlss-update-current", await bed.RunAsync(Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task An_entry_dropped_by_the_update_is_a_note()
    {
        using UpdateBed bed = new(testContext, At("A/nvngx_dlss.dll", "3.7.20"), At("B/nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("A/nvngx_dlss.dll"));
        File.Delete(bed.PathOf("A/nvngx_dlss.dll.second-light-backup"));
        _ = bed.Nvidia.Published("v310.9.16", "310.6.0", NewDlssg, NewDlssd);

        Transcripts.AssertSame("dlss-update-note", await bed.RunAsync(Ct, bed.Root, "--dlss-update"));
    }

    [TestMethod]
    public async Task A_game_with_an_anti_cheat_is_refused_with_the_hint_and_updated_with_anticheat_anyway()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), TreeFile.Text("EasyAntiCheat/EasyAntiCheat_x64.dll", "eac"));

        Transcripts.AssertSame("dlss-update-anticheat", await bed.RunAsync(Ct, bed.Root, "--dlss-update"));
        CliResult anyway = await bed.RunAsync(Ct, bed.Root, "--dlss-update", "--anticheat-anyway");

        Assert.AreEqual(0, anyway.Code, anyway.Error);
        Assert.AreEqual(NewDlss, await bed.VersionAsync("nvngx_dlss.dll"));
    }

    [TestMethod]
    public async Task A_refusal_is_an_error_and_exits_1()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        _ = bed.Service.Fakes.Processes.Run(bed.PathOf("Game.exe"));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-update");

        Assert.AreEqual(1, result.Code);
        Assert.AreEqual("error: Game.exe is running from this game's folder. Close it first - Windows does not let anything replace a file a running program has open.\n", result.Error);
    }

    [TestMethod]
    public async Task Family_given_twice_updates_both_families_and_no_other()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"), At("nvngx_dlssd.dll", "3.7.0"));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-update", "--family", "dlss", "--family", "dlssd");

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual("3.5.0", await bed.VersionAsync("nvngx_dlssg.dll"));
        Assert.AreEqual(NewDlssd, await bed.VersionAsync("nvngx_dlssd.dll"));
        Assert.Contains("Done - 2 runtimes updated.", result.Out);
    }

    [TestMethod]
    public async Task Ctrl_C_during_the_download_exits_130_with_the_game_as_it_was()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        bed.Nvidia.Fetching = _ => cancel.Cancel();
        TreeSnapshot before = bed.Folder();

        CliResult result = await bed.RunAsync(cancel.Token, bed.Root, "--dlss-update");

        Assert.AreEqual(130, result.Code, result.Error);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_restore_prints_each_entry_taken_back_and_exits_0()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        _ = await bed.UpdatedAsync();
        File.Delete(bed.PathOf("nvngx_dlssg.dll"));

        Transcripts.AssertSame("dlss-restore", await bed.RunAsync(Ct, bed.Root, "--dlss-restore"));
    }

    [TestMethod]
    public async Task A_restore_with_nothing_to_take_back_exits_0()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));

        CliResult result = await bed.RunAsync(Ct, bed.Root, "--dlss-restore");

        Assert.AreEqual(0, result.Code);
        Assert.AreEqual("game    : Game\nnothing : No runtime of this game was updated here, so there is no original to put back.\n", result.Out);
    }
}
