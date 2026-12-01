using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>A full drive during the gather is the tool's own failure, never a source's: it stops the gather with its explanation.</summary>
[TestClass]
public sealed class GatherDiskFullTests(TestContext testContext)
{
    [TestMethod]
    public async Task A_full_drive_while_fetching_an_extra_stops_the_gather_with_the_drives_explanation()
    {
        using GatherBed bed = new GatherBed(testContext).RemixRuntime();

        DiskFullException full = await Assert.ThrowsAsync<DiskFullException>(() => bed.GatherExtraOnAFullDriveAsync(ComponentIds.RemixRuntime));

        StringAssert.StartsWith(full.Explain(gameFolder: null, new DriveFreeSpace()), "Out of disk space on ", StringComparison.Ordinal);
    }
}
