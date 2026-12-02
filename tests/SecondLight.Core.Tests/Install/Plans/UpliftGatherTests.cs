using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components.Fetch;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What the gather fetches for uplift: GITC-Uplift's release, checked against its sums, every file by its name.</summary>
[TestClass]
public sealed class UpliftGatherTests(TestContext testContext)
{
    [TestMethod]
    public async Task Uplift_gathers_its_release_whole()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().Uplift();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.Uplift);

        Assert.AreEqual("dlssd=310.9.16, dlssnr=310.9.16-nvidia, reshade=6.8.0, uplift=v2.1.0", GatherBedRuns.Versions(files));
        Assert.AreEqual(FileFacts.Of(FetchFixtures.Addon32), files.Of(ComponentIds.Uplift, "gitc-uplift.addon32").Facts);
        Assert.IsTrue(files.Holds(ComponentIds.Uplift, "UpliftMask.fx"));
    }
}
