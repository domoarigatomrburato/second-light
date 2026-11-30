using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The person's own frame generation files on the optiscaler route: placed from the tool's copy, taken out again, refused before anything is written (routes.md, "Own frame generation files").</summary>
[TestClass]
public sealed class OwnFrameGenerationTests(TestContext testContext)
{
    private static readonly RouteSettings _sm86 = RouteSettings.Default with { OwnFrameGeneration = OwnFrameGeneration.Sm86 };

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A 1 MB DLL read for its marks.
    public async Task An_OptiScaler_under_their_name_is_no_foreign_file()
    {
        using GameTree store = GatherFiles.OwnStore(GameFolders.Dll("sm86"));
        using PlanBed bed = OverOptiScaler(store);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.OptiScaler);

        Assert.AreEqual("", await bed.RefusedAsync(plan, Ct));
        Assert.AreEqual("place version.dll, place dlssg_sm86.ini", plan.Group("Placing your own frame generation files"));
        Assert.Contains("frame generation files (dlssg_for_sm86): experimental, not run on this project's own card; please share the result", plan.Warnings());
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two transactions over a 1 MB DLL read for its marks.
    public async Task They_go_in_over_an_OptiScaler_under_their_name_and_uninstall_puts_it_back()
    {
        using GameTree store = GatherFiles.OwnStore(GameFolders.Dll("sm86"));
        using PlanBed bed = OverOptiScaler(store);

        Assert.IsTrue(await bed.RoundTripAsync(RouteId.OptiScaler, installed => installed.Bed.Holds("version.dll", CachedComponents.Bytes(ComponentIds.OwnFrameGeneration, "version.dll")), Ct));
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // Two transactions.
    public async Task Turned_off_on_a_reinstall_they_go()
    {
        using PlanBed bed = new() { Settings = _sm86 };
        TreeSnapshot empty = bed.Bed.Snapshot();

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string withFiles = bed.AddedSince(empty);
        bed.Settings = RouteSettings.Default;
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string without = bed.AddedSince(empty);

        Assert.Contains("dlssg_sm86.ini", withFiles);
        Assert.DoesNotContain("dlssg_sm86.ini", without);
        Assert.DoesNotContain("version.dll", without);
    }

    [TestMethod]
    [DataRow("name", "OptiScaler would load as version.dll here, the name dlssg_for_sm86 needs.")]
    [DataRow("gone", "The dlssg_for_sm86 files you added are no longer in the tool's folder.")]
    [DataRow("32-bit", "The dlssg_for_sm86 file version.dll you added is not a 64-bit Windows DLL.")]
    [DataRow("taken", "version.dll is already in")]
    public async Task Each_refusal_comes_before_anything_is_written(string why, string says)
    {
        using GameTree store = GatherFiles.OwnStore(why == "32-bit" ? new TestPe(TestPe.I386).ToBytes() : GameFolders.Dll("sm86"));
        using PlanBed bed = Refused(why, store);
        TreeSnapshot before = bed.Bed.Snapshot();

        InstallCheck check = await bed.CheckAsync(await bed.PlanAsync(Ct, route: RouteId.OptiScaler), Ct);

        check.AssertSays(BlockerKind.OwnFrameGeneration, says);
        before.AssertSame(bed.Bed.Snapshot());
    }

    // An OptiScaler as version.dll, the name dlssg_for_sm86 needs, the tool's copy of those files in store.
    private static PlanBed OverOptiScaler(GameTree store) =>
        new(TreeFile.Bytes("version.dll", Markers.OptiScalerDll)) { Settings = _sm86, OwnFrameGenerationStore = store.Root };

    // The folder and the settings that refuse the files for why, the tool's copy in store unless it is gone.
    private static PlanBed Refused(string why, GameTree store) =>
        new(why == "taken" ? [TreeFile.Bytes("version.dll", GameFolders.Dll("another mod"))] : [])
        {
            Settings = why == "name" ? _sm86 with { OptiScalerLoadsAs = OptiScalerProxy.Version } : _sm86,
            OwnFrameGenerationStore = why == "gone" ? null : store.Root,
        };
}
