using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Games;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>Each row of "How a DLSS 5 install and the update stack" (dlss-updates.md), on a game whose <c>nvngx_dlss.dll</c> 3.7.20 sits beside its executable.</summary>
[TestClass]
public sealed class UpdateStackTests(TestContext testContext)
{
    [TestMethod]
    public async Task An_install_that_keeps_the_games_DLSS_leaves_the_entry_the_updates()
    {
        using UpdateBed bed = await UpdatedThenInstalledAsync(keepGameDlss: true);

        Assert.AreEqual(RuntimeState.Updated, await StateAsync(bed));
        Assert.AreEqual(NewDlss, await bed.VersionAsync(Dlss));
        Assert.Contains($"{Dlss} update", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task Removing_that_install_takes_back_only_its_own_and_the_file_still_reads_updated()
    {
        using UpdateBed bed = await UpdatedThenInstalledAsync(keepGameDlss: true);

        await UpdateStacks.UninstallAsync(bed, testContext.CancellationToken);

        Assert.AreEqual($"{Dlss} update", await bed.LayersAsync());
        Assert.AreEqual(RuntimeState.Updated, await StateAsync(bed));
    }

    [TestMethod]
    public async Task A_removal_cancelled_in_its_transaction_says_what_the_record_still_lists_and_how_it_ended()
    {
        using UpdateBed bed = new(testContext, At($"A/{Dlss}", "3.7.20"), At("nvngx_dlssg.dll", "3.5.0"));
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss: false, testContext.CancellationToken);
        _ = await bed.UpdatedAsync();

        UninstallCancelledException cancelled = await UpdateStacks.CancelledUninstallAsync(bed, "A", testContext.CancellationToken);

        Assert.AreEqual(
            "dxgi.dll|ReShade.ini|nvngx_dlssnr.dll|nvngx_dlss.dll|A/nvngx_dlss.dll|dlss5-bridge.addon64|renodx-dlss5.addon64|dlss5-bridge.cfg|nvngx_dlssg.dll",
            string.Join("|", cancelled.Left));
        Assert.AreEqual("Nothing was changed. The uninstall was cancelled.", cancelled.Failed?.Note.OneLine);
    }

    [TestMethod]
    public async Task Restore_original_under_that_install_takes_back_only_the_update()
    {
        using UpdateBed bed = await UpdatedThenInstalledAsync(keepGameDlss: true);

        DlssRestoreOutcome outcome = await bed.RestoreAsync();

        Assert.AreEqual("SuperResolution nvngx_dlss.dll: 310.4.0 -> 3.7.20", outcome.Restored());
        Assert.DoesNotContain("update", await bed.LayersAsync());
        Assert.Contains("dlss5", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task An_install_that_places_its_own_build_takes_the_entry_over()
    {
        using UpdateBed bed = await UpdatedThenInstalledAsync(keepGameDlss: false);

        Assert.AreEqual(RuntimeState.Install, await StateAsync(bed));
        Assert.Contains($"{Dlss} dlss5", await bed.LayersAsync());
        Assert.DoesNotContain("update", await bed.LayersAsync());
    }

    [TestMethod]
    public async Task Removing_that_install_puts_the_games_own_back_and_the_update_is_offered_again()
    {
        using UpdateBed bed = await UpdatedThenInstalledAsync(keepGameDlss: false);

        await UpdateStacks.UninstallAsync(bed, testContext.CancellationToken);

        Assert.AreEqual("3.7.20", await bed.VersionAsync(Dlss));
        Assert.AreEqual(RuntimeState.Original, await StateAsync(bed));
        Assert.AreEqual($"SuperResolution {Dlss} 3.7.20 -> 310.4.0 backed up", (await bed.UpdatedAsync()).Replaced());
    }

    [TestMethod]
    public async Task A_file_the_install_swapped_first_can_be_updated_once_the_install_is_removed()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss: false, testContext.CancellationToken);
        Assert.AreEqual(DlssRefusalKind.Nothing, (await bed.UpdateAsync()).Refusal?.Kind);

        await UpdateStacks.UninstallAsync(bed, testContext.CancellationToken);

        Assert.AreEqual($"SuperResolution {Dlss} 3.7.20 -> 310.4.0 backed up", (await bed.UpdatedAsync()).Replaced());
    }

    private async Task<UpdateBed> UpdatedThenInstalledAsync(bool keepGameDlss)
    {
        UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        _ = await bed.UpdatedAsync();
        await UpdateStacks.InstallBridgeAsync(bed, keepGameDlss, testContext.CancellationToken);
        return bed;
    }

    private static async Task<RuntimeState> StateAsync(UpdateBed bed) => (await bed.ReadAsync()).Files.Single(file => file.Path == Dlss).State;
}
