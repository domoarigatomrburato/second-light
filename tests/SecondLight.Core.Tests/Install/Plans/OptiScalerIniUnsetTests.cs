using System.Text;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// <c>OptiScaler.ini</c> on a reinstall after a setting went back to blank: a key the previous install of ours wrote goes back
/// to the package's value, else to its off value; a key we never wrote stays as the person left it.
/// </summary>
[TestClass]
public sealed class OptiScalerIniUnsetTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task Frame_generation_turned_off_takes_its_keys_back_to_their_off_values()
    {
        string ini = await ReinstalledAsync(RouteSettings.Default with { FrameGeneration = true }, RouteSettings.Default);

        StringAssert.EndsWith(ini, "\r\n[FrameGen]\r\nEnabled=false\r\nFGInput=auto\r\nFGOutput=auto\r\n\r\n[OptiFG]\r\nHUDFix=false\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task A_key_the_package_ships_goes_back_to_the_packages_value()
    {
        using PlanBed bed = new PlanBed { Settings = RouteSettings.Default with { FrameGeneration = true } }.WithOptiScaler(
            [.. CachedComponents.OptiScalerPackage.Where(file => file.Path != KnownFiles.OptiScalerIni), (KnownFiles.OptiScalerIni, Encoding.UTF8.GetBytes("[FrameGen]\r\nEnabled=auto\r\nFGOutput=nofg\r\n"))]);

        string ini = await ReinstalledAsync(bed, RouteSettings.Default);

        StringAssert.StartsWith(ini, "[FrameGen]\r\nEnabled=auto\r\nFGOutput=nofg\r\nFGInput=auto\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task Leaving_the_RTX_40_package_turns_its_unlock_off()
    {
        string ini = await ReinstalledAsync(RouteSettings.Default with { OptiScalerBuild = OptiScalerBuildKey.Wilsjo2Mfg }, RouteSettings.Default);

        StringAssert.Contains(ini, "[DLSSG]\r\nAdaMfgUnlock=false\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task A_cleared_overlay_key_goes_back_to_auto()
    {
        string ini = await ReinstalledAsync(RouteSettings.Default with { OverlayKey = 0x2D }, RouteSettings.Default);

        StringAssert.Contains(ini, "[Menu]\r\nShortcutKey=auto\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task Dials_back_to_blank_go_back_to_auto_and_the_default_preset_and_style()
    {
        string ini = await ReinstalledAsync(
            RouteSettings.Default with { ModelResolution = 50, OptiScalerPreset = NeuralPreset.Preset1, OptiScalerStyle = NeuralStyle.Natural },
            RouteSettings.Default);

        StringAssert.Contains(ini, "[DlssNr]\r\nEnabled=true\r\nWorkingScale=auto\r\nPreset=0\r\nStyle=0\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task A_key_the_person_set_by_hand_and_we_never_wrote_stays()
    {
        using PlanBed bed = new();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string path = bed.Tree.PathOf("OptiScaler.ini");
        await File.WriteAllTextAsync(path, await File.ReadAllTextAsync(path, Ct) + "\r\n[Menu]\r\nShortcutKey=0x24\r\n", Ct);

        string ini = (await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Text("OptiScaler.ini");

        StringAssert.Contains(ini, "[Menu]\r\nShortcutKey=0x24\r\n", StringComparison.Ordinal);
    }

    private async Task<string> ReinstalledAsync(RouteSettings before, RouteSettings after)
    {
        using PlanBed bed = new() { Settings = before };
        return await ReinstalledAsync(bed, after);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // A transaction, then a plan.
    public async Task Frame_generation_keys_a_package_without_its_libraries_never_wrote_stay_as_the_person_set_them()
    {
        using PlanBed bed = WithoutFrameGenerationLibraries();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        await HandSetAsync(bed, "\r\n[FrameGen]\r\nEnabled=true\r\nFGOutput=xefg\r\n");
        bed.Settings = RouteSettings.Default;

        string ini = (await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Text("OptiScaler.ini");

        StringAssert.Contains(ini, "[FrameGen]\r\nEnabled=true\r\nFGOutput=xefg\r\n", StringComparison.Ordinal);
    }

    // A bed choosing frame generation whose OptiScaler package lacks the FSR 3.1 libraries.
    private static PlanBed WithoutFrameGenerationLibraries() =>
        new PlanBed { Settings = RouteSettings.Default with { FrameGeneration = true } }.WithOptiScaler(
            [.. CachedComponents.OptiScalerPackage.Where(file => !OptiScalerIni.FrameGenerationLibraries.Contains(file.Path))]);

    // lines added by hand at the end of the installed OptiScaler.ini.
    private async Task HandSetAsync(PlanBed bed, string lines)
    {
        string path = bed.Tree.PathOf("OptiScaler.ini");
        await File.WriteAllTextAsync(path, await File.ReadAllTextAsync(path, Ct) + lines, Ct);
    }

    // The file a reinstall with after writes, over an install with the bed's settings.
    private async Task<string> ReinstalledAsync(PlanBed bed, RouteSettings after)
    {
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        bed.Settings = after;
        return (await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Text("OptiScaler.ini");
    }
}
