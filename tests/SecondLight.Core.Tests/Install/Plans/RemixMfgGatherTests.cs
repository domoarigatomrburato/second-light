using System.Net;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// What the gather fetches for the Remix runtime swap, and for RTX 40 multi-frame generation, an extra the install carries on
/// without: a release that changed shape or a tag GitHub does not answer is kept as the reason the plan warns with.
/// </summary>
[TestClass]
public sealed class RemixMfgGatherTests(TestContext testContext)
{
    private const string Asi = "RTX40MFG.asi";

    [TestMethod]
    public async Task The_swap_gathers_the_pinned_runtimes_two_files_under_their_names()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().RemixRuntime();

        GatheredFiles files = await bed.GatherAsync(settings => settings with { SwapRemixRuntime = true }, RouteId.Remix, GatherFiles.Rtx50Game with { Api = GraphicsApi.DX9 });

        Assert.AreEqual($"dlssnr=310.9.16-nvidia, remix_runtime={ListedComponents.RemixRuntimePin}", GatherBedRuns.Versions(files));
        CollectionAssert.AreEqual(GatherFiles.Dll("lunks " + KnownFiles.RemixNgx), GatherBedRuns.Read(files, ComponentIds.RemixRuntime, KnownFiles.RemixNgx));
    }

    [TestMethod]
    public async Task The_swapped_runtimes_fork_is_read_from_its_download()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().RemixRuntime(" rtx.neuralUplift");

        GatheredFiles files = await bed.GatherAsync(settings => settings with { SwapRemixRuntime = true }, RouteId.Remix, GatherFiles.Rtx50Game with { Api = GraphicsApi.DX9 });

        Assert.AreEqual(RemixFlavour.Uplift, files.SwappedFlavour);
    }

    [TestMethod]
    public async Task A_runtime_tag_GitHub_does_not_have_is_kept_as_the_reason_and_the_gather_goes_on()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror();
        bed.Components.Server.Answer(ComponentsBed.Api(ComponentRepositories.RemixRuntime, "/tags/" + ListedComponents.RemixRuntimePin), HttpStatusCode.NotFound, /*lang=json,strict*/ """{"message":"Not Found"}""");

        GatheredFiles files = await bed.GatherAsync(settings => settings with { SwapRemixRuntime = true }, RouteId.Remix, GatherFiles.Rtx50Game with { Api = GraphicsApi.DX9 });

        Assert.Contains(ListedComponents.RemixRuntimePin, files.Failure(ComponentIds.RemixRuntime)!);
        Assert.AreEqual("dlssnr=310.9.16-nvidia", GatherBedRuns.Versions(files));
    }

    [TestMethod]
    public async Task Multi_frame_generation_gathers_the_unlock_and_the_loader()
    {
        using GatherBed bed = Rtx40Mirror().Mfg().AsiLoader();

        GatheredFiles files = await GatherAsync(bed);

        Assert.AreEqual(ListedComponents.MfgPin, files.Versions[ComponentIds.Mfg]);
        Assert.AreEqual(ListedComponents.AsiLoaderPin, files.Versions[ComponentIds.AsiLoader]);
        CollectionAssert.AreEqual(GatherFiles.Dll(Asi), GatherBedRuns.Read(files, ComponentIds.Mfg, Asi));
        CollectionAssert.AreEqual(GatherFiles.Dll("loader"), GatherBedRuns.Read(files, ComponentIds.AsiLoader, KnownFiles.Dinput8));
    }

    [TestMethod]
    public async Task An_unlock_release_of_another_shape_is_kept_as_the_reason_and_the_gather_goes_on()
    {
        using GatherBed bed = Rtx40Mirror().Mfg(ListedComponents.MfgFiles.SkipLast(1)).AsiLoader();

        GatheredFiles files = await GatherAsync(bed);

        Assert.Contains(ListedComponents.MfgFiles[^1], files.Failure(ComponentIds.Mfg)!);
        Assert.IsFalse(files.Versions.ContainsKey(ComponentIds.Mfg));
        Assert.IsTrue(files.Versions.ContainsKey(ComponentIds.ReShade));
    }

    [TestMethod]
    public async Task A_loader_tag_GitHub_does_not_have_is_kept_as_the_reason()
    {
        using GatherBed bed = Rtx40Mirror().Mfg();
        bed.Components.Server.Answer(ComponentsBed.Api(ComponentRepositories.AsiLoader, "/tags/" + ListedComponents.AsiLoaderPin), HttpStatusCode.NotFound, /*lang=json,strict*/ """{"message":"Not Found"}""");

        GatheredFiles files = await GatherAsync(bed);

        Assert.Contains(ListedComponents.AsiLoaderPin, files.Failure(ComponentIds.AsiLoader)!);
        Assert.IsNull(files.Failure(ComponentIds.Mfg));
    }

    // A mirror with a dlssnr build for RTX 40 and RTX 50, and a nvngx_dlss.dll.
    private GatherBed Rtx40Mirror() => new GatherBed(testContext).Mirror(
        ("dlssnr-310.9.20", KnownFiles.NeuralRendering, GatherFiles.Dlssnr(89, 120)),
        ("dlss-310.9.16", KnownFiles.Dlss, GatherFiles.Dll("mirror dlss")));

    // Native on MfgBeds' RTX 40 game, the box on.
    private static Task<GatheredFiles> GatherAsync(GatherBed bed) =>
        bed.GatherAsync(settings => settings with { MultiFrameGeneration = true, RayReconstructionLabel = null }, facts: MfgBeds.Facts);
}
