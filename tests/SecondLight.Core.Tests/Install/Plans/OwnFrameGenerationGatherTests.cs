using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The person's own frame generation files, gathered from the tool's copy.</summary>
[TestClass]
public sealed class OwnFrameGenerationGatherTests(TestContext testContext)
{
    [TestMethod]
    public async Task They_come_from_the_tools_copy_their_sets_name_the_version()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().OptiScaler();
        using GameTree store = GatherFiles.OwnStore(GameFolders.Dll("sm86"));

        GatheredFiles files = await bed.GatherSm86Async(store.Root);

        Assert.AreEqual("sm86", files.Versions[ComponentIds.OwnFrameGeneration]);
        CollectionAssert.AreEqual(GameFolders.Dll("sm86"), GatherBedRuns.Read(files, ComponentIds.OwnFrameGeneration, "version.dll"));
    }

    [TestMethod]
    public async Task Files_gone_between_the_check_and_the_gather_stop_it()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().OptiScaler();
        using var store = GameTree.Of(TreeFile.Text("readme.txt", "no files here"));

        _ = await Assert.ThrowsAsync<IOException>(() => bed.GatherSm86Async(store.Root));
    }
}
