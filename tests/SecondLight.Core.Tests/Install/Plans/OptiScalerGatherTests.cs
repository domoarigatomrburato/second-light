using System.Text;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>What the gather fetches for optiscaler: OptiScaler's package whole, with the bytes of its own settings file.</summary>
[TestClass]
public sealed class OptiScalerGatherTests(TestContext testContext)
{
    [TestMethod]
    public async Task The_package_is_gathered_whole_its_release_tag_the_version()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().OptiScaler();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.OptiScaler);

        Assert.AreEqual($"dlssnr=310.9.16-nvidia, optiscaler={GatherBed.OptiScalerTag}", GatherBedRuns.Versions(files));
        Assert.IsTrue(files.Holds(ComponentIds.OptiScaler, KnownFiles.OptiScalerDll));
        Assert.IsTrue(files.Holds(ComponentIds.OptiScaler, OptiScalerIni.FrameGenerationLibraries[0]));
        Assert.IsFalse(files.Holds(ComponentIds.OptiScaler, OptiScalerIni.FrameGenerationLibraries[1]));
    }

    [TestMethod]
    public async Task The_packages_own_settings_file_is_read_for_a_new_one_to_start_from()
    {
        using GatherBed bed = new GatherBed(testContext).UsualMirror().OptiScaler();

        GatheredFiles files = await bed.GatherAsync(route: RouteId.OptiScaler);

        Assert.AreEqual(CachedComponents.OptiScalerIniText, Encoding.UTF8.GetString(files.Content(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni).Span));
    }
}
