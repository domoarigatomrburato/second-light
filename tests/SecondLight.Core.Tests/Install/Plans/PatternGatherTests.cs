using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// Files only a download reveals, once gathered: real files the transaction places, the room weighed again over them, and the
/// refusals that need the gathered versions asked before anything is written.
/// </summary>
[TestClass]
public sealed class PatternGatherTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task Once_gathered_the_plan_holds_only_real_files_and_the_transaction_places_them()
    {
        using PatternBed bed = new(testContext);
        InstallPlan plan = await bed.GatheredPlanAsync(bed.Gathered(), Ct);

        _ = await bed.Refusal.Bed.CommitAsync(plan, Ct);

        Assert.IsTrue(plan is { NeedsGathering: false } && plan.Shaders() == PatternBed.Placed, plan.Shaders());
        Assert.IsTrue(bed.Refusal.Bed.Holds("reshade-shaders/Shaders/sub/b.fxh", "// b"u8.ToArray()));
        Assert.IsFalse(bed.Refusal.Bed.Exists("reshade-shaders/Shaders/README.md"));
    }

    [TestMethod]
    public async Task The_room_is_weighed_again_over_the_real_files_after_the_gather()
    {
        using PatternBed bed = new(testContext);
        bed.Refusal.Drive = PatternBed.Tight;

        InstallCheck preview = await bed.CheckPreviewAsync(Ct);
        InstallCheck gathered = await bed.CheckGatheredAsync(bed.Gathered(), Ct);

        preview.AssertAllowed();
        Assert.AreEqual("FreeSpace", gathered.Kinds());
    }

    [TestMethod]
    public async Task A_refusal_of_the_gathered_versions_stops_the_install_before_anything_is_written()
    {
        using PatternBed bed = new(testContext);
        TreeSnapshot before = bed.Refusal.Bed.Snapshot();

        InstallCheck refused = await bed.CheckGatheredAsync(bed.GatheredWith("6.7.3"), Ct, bed.Plan(RouteId.Uplift), GraphicsApi.Vulkan);
        InstallCheck allowed = await bed.CheckGatheredAsync(bed.GatheredWith("6.8.0"), Ct, bed.Plan(RouteId.Uplift), GraphicsApi.Vulkan);

        Assert.Contains("UpliftReShade", refused.Kinds());
        Assert.DoesNotContain("UpliftReShade", allowed.Kinds());
        before.AssertSame(bed.Refusal.Bed.Snapshot());
    }

    [TestMethod]
    public async Task A_package_without_the_files_its_pattern_names_refuses_the_install()
    {
        using PatternBed bed = new(testContext);

        InstallCheck check = await bed.CheckGatheredAsync(bed.Gathered(), Ct, bed.Plan(memberFolder: "Effects"));

        check.AssertSays(BlockerKind.Plan, "holds no file for reshade-shaders/Shaders/*");
    }

    [TestMethod]
    public async Task A_component_gathered_file_by_file_offers_those_files_and_one_never_gathered_is_an_error()
    {
        GatheredFiles gathered = new();
        gathered.Add("runtime", "nvngx_dlss.dll", "cached.dll", PlanBeds.Facts([1]), null);

        Assert.IsTrue(await gathered.MembersAsync("runtime", Ct) is [{ Path: "nvngx_dlss.dll", Cached: "cached.dll" }]);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => gathered.MembersAsync("never", Ct));
    }
}
