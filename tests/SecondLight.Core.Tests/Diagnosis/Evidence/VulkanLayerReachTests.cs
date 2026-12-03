using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A game started as administrator reads only the machine's list of Vulkan layers, its 32-bit view for a 32-bit game.</summary>
[TestClass]
public sealed class VulkanLayerReachTests
{
    private static readonly VulkanLayerRegistration _machine64 = new(RegistryRoot.LocalMachine, RegistryView.Registry64, "ReShade64.json", Enabled: true, ManifestThere: true, Fits64: true, Fits32: false);
    private static readonly VulkanLayerRegistration _machine32 = new(RegistryRoot.LocalMachine, RegistryView.Registry32, "ReShade32.json", Enabled: true, ManifestThere: true, Fits64: false, Fits32: true);

    [TestMethod]
    public void A_layer_on_the_machine_s_list_reaches_an_elevated_game_of_its_bits()
    {
        Assert.IsTrue(new[] { _machine64 }.ReachesElevated(bits32: false));
        Assert.IsTrue(new[] { _machine32 }.ReachesElevated(bits32: true));
    }

    [TestMethod]
    public void A_layer_on_the_person_s_list_alone_does_not() =>
        Assert.IsFalse(new[] { _machine64 with { Root = RegistryRoot.CurrentUser } }.ReachesElevated(bits32: false));

    [TestMethod]
    public void A_layer_for_the_other_bits_or_in_the_other_view_does_not()
    {
        Assert.IsFalse(new[] { _machine64 }.ReachesElevated(bits32: true));
        Assert.IsFalse(new[] { _machine32 with { View = RegistryView.Registry64 } }.ReachesElevated(bits32: true));
    }

    [TestMethod]
    public void A_disabled_layer_or_one_whose_manifest_is_gone_does_not()
    {
        Assert.IsFalse(new[] { _machine64 with { Enabled = false } }.ReachesElevated(bits32: false));
        Assert.IsFalse(new[] { _machine64 with { ManifestThere = false } }.ReachesElevated(bits32: false));
    }
}
