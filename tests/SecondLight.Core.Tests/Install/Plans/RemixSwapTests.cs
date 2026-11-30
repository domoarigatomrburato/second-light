using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>remix.md, "The runtime swap": whose runtime it is, by the record's hashes, row by row of its table.</summary>
[TestClass]
public sealed class RemixSwapTests(TestContext testContext)
{
    private const string Swap = "Swapping the Remix runtime";
    private const string Runtime = ".trex/d3d9.dll";
    private const string Ngx = ".trex/remix_nvngx.dll";

    private static readonly byte[] _nvidias = RemixBeds.Runtime(null);
    private static readonly byte[] _updated = GameFolders.Dll("NVIDIA's runtime, the mod's update");

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Swap_on_and_no_pass_swaps_with_a_warning_the_mods_runtime_backed_up_and_put_back_by_uninstall()
    {
        using PlanBed bed = Mod(null);

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("place .trex/d3d9.dll, place .trex/remix_nvngx.dll", plan.Group(Swap));
        Assert.Contains("the mod's own Remix runtime is being replaced; it is backed up", plan.Warnings());
        Assert.Contains("experimental: a mod's runtime is often a fork", plan.Notes());
        Assert.AreEqual(GameFolders.RtxNeuralKey, plan.Edit().Key);
        await bed.AssertUninstallRestoresAsync(RouteId.Remix, Ct, "rtx.conf");
    }

    [TestMethod]
    public async Task Swap_on_and_our_runtime_renews_it()
    {
        using PlanBed bed = await SwappedAsync();

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("place .trex/d3d9.dll, place .trex/remix_nvngx.dll", plan.Group(Swap));
        Assert.AreEqual("", plan.Warnings());
    }

    [TestMethod]
    public async Task Swap_on_and_the_mods_own_runtime_with_the_pass_is_never_replaced()
    {
        using PlanBed bed = Mod("rtx.neuralUplift");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("", plan.Group(Swap));
        Assert.Contains("already has the neural pass, so it was not replaced", plan.Notes());
        Assert.AreEqual("rtx.neuralUplift.enable", plan.Edit().Key);
        Assert.IsFalse(plan.Header.Components.ContainsKey(ComponentIds.RemixRuntime));
        Assert.Contains("beta: all this does", plan.Notes());
        Assert.DoesNotContain("experimental:", plan.Notes());
    }

    [TestMethod]
    public async Task Swap_off_and_our_runtime_unchanged_keeps_it_ours()
    {
        using PlanBed bed = await SwappedAsync();
        byte[] ours = bed.Bed.Bytes(Runtime);
        bed.Settings = RouteSettings.Default;

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.Bed.InstallAsync(plan, Ct));

        Assert.AreEqual("keep .trex/d3d9.dll, keep .trex/remix_nvngx.dll", plan.Group(Swap));
        Assert.AreEqual("1.0", plan.Header.Components[ComponentIds.RemixRuntime]);
        CollectionAssert.AreEqual(ours, bed.Bed.Bytes(Runtime));
        CollectionAssert.AreEqual(_nvidias, bed.Bed.Bytes(Runtime + ".second-light-backup"));
    }

    [TestMethod]
    public async Task Swap_off_after_the_mod_updated_its_runtime_leaves_it_the_mods_and_supersedes_the_old_backup()
    {
        using PlanBed bed = await SwappedAsync();
        byte[] update = RemixBeds.Runtime("rtx.neuralUplift");
        await bed.WriteAsync(Runtime, update, Ct);

        await InstallWithoutSwapAsync(bed);
        _ = await bed.Bed.UninstallFinishedAsync(Ct);

        CollectionAssert.AreEqual(update, bed.Bed.Bytes(Runtime));
        CollectionAssert.AreEqual(_nvidias, bed.Bed.Bytes(Runtime + ".second-light-superseded"));
        Assert.IsFalse(bed.Bed.Exists(Runtime + ".second-light-backup"));
        Assert.IsNull(await bed.Bed.FindAsync(Ct));
    }

    [TestMethod]
    public async Task Swap_on_after_the_mod_updated_its_runtime_backs_up_the_update_and_supersedes_the_old_backup()
    {
        using PlanBed bed = await SwappedAsync();
        await bed.WriteAsync(Runtime, _updated, Ct);

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));

        CollectionAssert.AreEqual(_updated, bed.Bed.Bytes(Runtime + ".second-light-backup"));
        CollectionAssert.AreEqual(_nvidias, bed.Bed.Bytes(Runtime + ".second-light-superseded"));
        CollectionAssert.AreEqual(CachedComponents.Bytes(ComponentIds.RemixRuntime, KnownFiles.D3d9), bed.Bed.Bytes(Runtime));
    }

    [TestMethod]
    public async Task Swap_off_after_the_mod_replaced_only_d3d9_leaves_its_ngx_loader_on_disk_and_off_the_record()
    {
        using PlanBed bed = await SwappedAsync();
        byte[] loader = bed.Bed.Bytes(Ngx);
        await bed.WriteAsync(Runtime, RemixBeds.Runtime("rtx.neuralUplift"), Ct);

        await InstallWithoutSwapAsync(bed);

        CollectionAssert.AreEqual(loader, bed.Bed.Bytes(Ngx));
        Assert.DoesNotContain(Ngx, await bed.Bed.EntriesAsync(Ct));
        _ = await bed.Bed.UninstallFinishedAsync(Ct);
        CollectionAssert.AreEqual(loader, bed.Bed.Bytes(Ngx));
    }

    [TestMethod]
    public async Task Our_runtime_kept_when_its_download_failed_says_beta_not_that_swapping_can_break_the_mod()
    {
        using PlanBed bed = await SwappedAsync();
        bed.Files.Fail(ComponentIds.RemixRuntime, "GitHub did not answer");

        InstallPlan plan = await bed.PlanAsync(Ct, route: RouteId.Remix);

        Assert.AreEqual("keep .trex/d3d9.dll, keep .trex/remix_nvngx.dll", plan.Group(Swap));
        Assert.Contains("beta: all this does", plan.Notes());
        Assert.DoesNotContain("experimental:", plan.Notes());
    }

    // The mod: a game whose runtime carries marker (none: NVIDIA's own), with its rtx.conf, the swap on.
    private static PlanBed Mod(string? marker) => RemixBeds.Game(".trex", marker, RemixBeds.Conf("rtx.conf")).WithRuntimeSwap();

    // The swap turned off, and the route installed again.
    private async Task InstallWithoutSwapAsync(PlanBed bed)
    {
        bed.Settings = RouteSettings.Default;
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));
    }

    // NVIDIA's runtime swapped by a committed install.
    private async Task<PlanBed> SwappedAsync()
    {
        PlanBed bed = Mod(null);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.Remix, Ct));
        return bed;
    }
}
