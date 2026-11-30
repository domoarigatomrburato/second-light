using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The optiscaler route previewed, installed over another route and taken out again.</summary>
[TestClass]
public sealed class OptiScalerInstallTests(TestContext testContext)
{
    // A folder every optiscaler rule acts on: the game's own dxgi.dll, a hand-installed OptiScaler under another name, the
    // person's settings, a leftover of a release before 0.9, and a file under a path the package also has.
    private static TreeFile[] Busy =>
    [
        TreeFile.Bytes("dxgi.dll", GameFolders.Dll("the game's dxgi")),
        TreeFile.Bytes("version.dll", Markers.OptiScalerDll),
        TreeFile.Text("OptiScaler.ini", "; mine\r\n[DlssNr]\r\nEnabled=false\r\n"),
        TreeFile.Bytes("nvapi64.dll", GameFolders.Dll("old OptiScaler")),
        TreeFile.Text("Licenses/LICENSE.txt", "the person's"),
    ];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_preview_shows_the_package_as_one_pattern_line_and_refuses_nothing()
    {
        using PlanBed bed = new();

        InstallPlan preview = await bed.PlanAsync(Ct, PreviewFiles.Instance, RouteId.OptiScaler);
        var previewed = InstallPreview.Of(await bed.CheckAsync(preview, Ct));

        Assert.Contains("* (a pattern: the list is known after the download)", string.Join('\n', previewed.Lines()));
        Assert.AreEqual("", await bed.RefusedAsync(preview, Ct));
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction over a 1 MB DLL read for its marks.
    public async Task A_reinstall_does_not_say_again_what_the_first_install_moved_aside()
    {
        using PlanBed bed = new(TreeFile.Bytes("nvapi64.dll", GameFolders.Dll("old OptiScaler")), TreeFile.Bytes("version.dll", Markers.OptiScalerDll));
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));

        string notes = (await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Notes();

        Assert.DoesNotContain("before 0.9", notes);
        Assert.DoesNotContain("another OptiScaler", notes);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two transactions.
    public async Task The_preview_over_another_route_lists_its_files_as_taken_out_and_over_optiscaler_keeps_the_packages()
    {
        using PlanBed bed = new();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Native, Ct));
        string overNative = await CleanedUpAsync(bed);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string overOptiScaler = await CleanedUpAsync(bed);

        Assert.Contains("ReShade.ini", overNative);
        Assert.Contains("renodx-dlss5.addon64", overNative);
        Assert.DoesNotContain("Licenses/LICENSE.txt", overOptiScaler);
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)] // Four transactions.
    public async Task Switching_between_optiscaler_and_native_leaves_nothing_of_the_other()
    {
        using PlanBed bed = new();
        TreeSnapshot empty = bed.Bed.Snapshot();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Native, Ct));
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string afterOptiScaler = bed.AddedSince(empty);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Native, Ct));
        string afterNative = bed.AddedSince(empty);

        Assert.AreEqual(
            "dxgi.dll, Licenses/LICENSE.txt, nvngx.dll_dlssnr.dll, nvngx_dlss.dll, nvngx_dlssnr.dll, OptiScaler.ini, OptiScaler/amd_fidelityfx_framegeneration_dx12.dll, OptiScaler/amd_fidelityfx_loader_dx12.dll, second-light.json",
            afterOptiScaler);
        Assert.AreEqual(PlanBedFolder.NativeFiles, afterNative);
        Assert.IsTrue(bed.Bed.Holds("dxgi.dll", CachedComponents.Bytes("reshade", "ReShade64.dll")));
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)] // Two transactions over 1 MB DLLs read for their marks.
    public async Task Installing_optiscaler_then_uninstalling_leaves_the_folder_byte_for_byte_as_it_was()
    {
        using PlanBed bed = new(Busy);
        TreeSnapshot before = bed.Bed.Snapshot();

        TreeSnapshot installed = await bed.RoundTripAsync(RouteId.OptiScaler, folder => folder.Bed.Snapshot(), Ct);

        Assert.IsNotNull(before.Difference(installed), "the install changed the folder");
    }

    // What the optiscaler preview over the folder as it is takes out of the way first.
    private async Task<string> CleanedUpAsync(PlanBed bed) =>
        string.Join(", ", InstallPreview.Of(await bed.CheckAsync(await bed.PlanAsync(Ct, PreviewFiles.Instance, RouteId.OptiScaler), Ct)).CleanedUp);
}
