using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The uplift route installed: what it moved aside back on uninstall, none of its files left after a switch (routes.md, route-switch purging).</summary>
[TestClass]
public sealed class UpliftInstallTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two transactions.
    public async Task Somebody_elses_nvngx_dlssnr_moved_aside_comes_back_on_uninstall()
    {
        using PlanBed bed = new(TreeFile.Bytes("nvngx_dlssnr.dll", GameFolders.Dll("another mod's")));

        Assert.IsFalse(await bed.RoundTripAsync(RouteId.Uplift, installed => File.Exists(installed.Tree.PathOf("nvngx_dlssnr.dll")), Ct), "moved aside while uplift is in");
    }

    [TestMethod]
    public async Task A_reinstall_does_not_say_again_that_the_neighbour_was_moved_aside()
    {
        using PlanBed bed = new(TreeFile.Bytes("nvngx_dlssnr.dll", GameFolders.Dll("another mod's")));
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Uplift, Ct));

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Uplift);

        Assert.DoesNotContain("moved aside: on RTX 50", plan.Notes());
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two transactions.
    public async Task Switching_from_uplift_to_native_leaves_none_of_its_files()
    {
        using PlanBed bed = new();
        TreeSnapshot empty = bed.Bed.Snapshot();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Uplift, Ct));
        string afterUplift = bed.AddedSince(empty);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Native, Ct));
        string afterNative = bed.AddedSince(empty);

        Assert.AreEqual(
            "dxgi.dll, gitc-uplift-helper64.exe, gitc-uplift.addon32, gitc-uplift.addon64, GITC-Uplift/nvngx_dlssnr.dll, reshade-shaders/Shaders/Uplift.fx, reshade-shaders/Shaders/UpliftMask.fx, ReShade.ini, second-light.json",
            afterUplift);
        Assert.AreEqual(PlanBedFolder.NativeFiles, afterNative);
    }
}
