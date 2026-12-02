using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Graphics;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// NVIDIA's files an update writes (dlss-updates.md, "Update, one game", steps 3, 6 to 8): offline, each check a fetched file
/// must pass, the stamps' download reused, the targets read again after the download, and a cancel rolled back.
/// </summary>
[TestClass]
public sealed class UpdateDownloadTests(TestContext testContext)
{
    [TestMethod]
    public async Task Offline_with_no_kept_stamps_says_so_and_writes_nothing()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        bed.Nvidia.Offline = true;
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Offline, "NVIDIA's build list could not be read. Check the connection and try again."), outcome.Refusal);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_file_NVIDIA_did_not_sign_is_refused_even_from_the_cache()
    {
        using UpdateBed bed = await NewestKeptAsync();
        bed.Signatures.Unsigned = true;

        await AssertRefusedAsync(bed, "nvngx_dlss.dll is not signed by NVIDIA - refusing to install it.");
    }

    [TestMethod]
    public async Task A_file_under_the_size_floor_is_refused()
    {
        using UpdateBed bed = await NewestKeptAsync();
        bed.ClearDownloads();
        _ = bed.Nvidia.Serve(KnownFiles.Dlss, Dll(NewDlss));

        await AssertRefusedAsync(bed, "nvngx_dlss.dll could not be downloaded: ");
    }

    [TestMethod]
    public async Task A_32_bit_file_is_refused()
    {
        using UpdateBed bed = await NewestKeptAsync();
        bed.ClearDownloads();
        _ = bed.Nvidia.Serve(KnownFiles.Dlss, Runtime(NewDlss, TestPe.I386));

        await AssertRefusedAsync(bed, "nvngx_dlss.dll could not be downloaded: ");
    }

    [TestMethod]
    public async Task A_file_over_the_size_ceiling_is_refused()
    {
        using UpdateBed bed = await NewestKeptAsync();
        bed.ClearDownloads();
        _ = bed.Nvidia.Serve(KnownFiles.Dlss, Runtime(NewDlss), declared: NvidiaFiles.MaxRawSize + 1);

        await AssertRefusedAsync(bed, "nvngx_dlss.dll could not be downloaded: ");
    }

    [TestMethod]
    public async Task A_second_update_downloads_nothing()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"), At("Copy/nvngx_dlss.dll", "3.7.20"));
        _ = await bed.UpdatedAsync();
        int first = bed.Nvidia.RawRequests;
        await File.WriteAllBytesAsync(bed.PathOf("nvngx_dlss.dll"), Dll("3.7.20"), testContext.CancellationToken);

        _ = await bed.UpdatedAsync();

        Assert.AreEqual(KnownFiles.NgxRuntimes.Count, first);
        Assert.AreEqual(first, bed.Nvidia.RawRequests);
    }

    [TestMethod]
    public async Task A_file_changed_during_the_download_stops_the_update_with_nothing_changed()
    {
        using UpdateBed bed = new(testContext, At("nvngx_dlss.dll", "3.7.20"));
        bed.Nvidia.Fetching = _ => File.WriteAllBytes(bed.PathOf("nvngx_dlss.dll"), Dll("3.8.10"));

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(new DlssRefusal(DlssRefusalKind.Changed, "nvngx_dlss.dll changed while the update was downloading (3.7.20 -> 3.8.10). Nothing was changed; check again."), outcome.Refusal);
        Assert.AreEqual("3.8.10", await bed.VersionAsync("nvngx_dlss.dll"));
        Assert.AreEqual("", await bed.LayersAsync());
    }

    // A bed whose game holds nvngx_dlss.dll 3.7.20, with NVIDIA's newest already read and kept, so a fetch is the update's own.
    private async Task<UpdateBed> NewestKeptAsync(params TreeFile[] more)
    {
        UpdateBed bed = new(testContext, [At("nvngx_dlss.dll", "3.7.20"), .. more]);
        Assert.IsNotNull((await bed.NewService().Dlss.NewestRuntimesAsync(testContext.CancellationToken)).Newest);
        return bed;
    }

    private static async Task AssertRefusedAsync(UpdateBed bed, string text)
    {
        TreeSnapshot before = bed.Folder();

        DlssUpdateOutcome outcome = await bed.UpdateAsync();

        Assert.AreEqual(DlssRefusalKind.Offline, outcome.Refusal?.Kind);
        StringAssert.StartsWith(outcome.Refusal!.Text, text, StringComparison.Ordinal);
        before.AssertSame(bed.Folder());
    }
}
