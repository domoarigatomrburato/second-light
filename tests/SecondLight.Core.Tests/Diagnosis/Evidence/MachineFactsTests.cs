using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
using SecondLight.Core.Tests.Library.Stores;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The machine's facts through the registry: the executable's compatibility flags, and ReShade's Vulkan layer registrations.</summary>
[TestClass]
public sealed class MachineFactsTests
{
    private const string Exe = @"C:\Games\Game\Game.exe";

    private const string Layers = @"Software\Khronos\Vulkan\ImplicitLayers";

    [TestMethod]
    public void The_flags_are_read_from_every_list_and_run_as_administrator_is_seen()
    {
        FakeRegistry registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, RegistryView.Registry64, MachineFacts.CompatibilityLayers, @"c:\games\game\game.exe", "~ RUNASADMIN")
            .Set(RegistryRoot.CurrentUser, RegistryView.Registry32, MachineFacts.CompatibilityLayers, Exe, "~ RUNASADMIN")
            .Machine32(MachineFacts.CompatibilityLayers, Exe, "~ HIGHDPIAWARE")
            .Machine(MachineFacts.CompatibilityLayers, @"C:\Games\Other.exe", "~ RUNASADMIN")
            .Machine(MachineFacts.CompatibilityLayers + @"\x", "y", "z");

        IReadOnlyList<CompatibilityFlags> flags = MachineFacts.CompatibilityFlagsOf(registry, Exe).Evidence!;

        Assert.HasCount(2, flags);
        Assert.AreEqual(RegistryRoot.CurrentUser, flags[0].Root);
        CollectionAssert.AreEqual((string[])["RUNASADMIN"], flags[0].Flags.ToArray());
        Assert.IsTrue(flags[0].RunsAsAdministrator);
        Assert.AreEqual(RegistryView.Registry32, flags[1].View);
        Assert.IsFalse(flags[1].RunsAsAdministrator);
    }

    [TestMethod]
    public void No_flags_or_only_the_marker_is_no_answer()
    {
        FakeRegistry registry = new FakeRegistry().Machine(MachineFacts.CompatibilityLayers, Exe, "~ ").Machine32(MachineFacts.CompatibilityLayers, Exe, 1);

        Assert.IsEmpty(MachineFacts.CompatibilityFlagsOf(registry, Exe).Evidence!);
    }

    [TestMethod]
    public void The_layers_are_read_from_the_user_s_list_and_each_view_of_the_machine_s()
    {
        using var tree = GameTree.Of(TreeFile.Text("layer/ReShade32.json", /*lang=json,strict*/ """{ "layer": { "library_path": ".\\ReShade32.dll" } }"""));
        string ours = tree.PathOf("layer/ReShade32.json");
        FakeRegistry registry = new FakeRegistry()
            .Set(RegistryRoot.CurrentUser, RegistryView.Registry64, Layers, ours, 0)
            .Set(RegistryRoot.CurrentUser, RegistryView.Registry64, Layers, @"C:\Steam\SteamOverlayVulkanLayer64.json", 0)
            .Machine(Layers, @"C:\Program Files\ReShade\ReShade64.json", 1)
            .Machine32(Layers, @"C:\Program Files\ReShade\reshade.JSON", "0");

        IReadOnlyList<VulkanLayerRegistration> layers = MachineFacts.VulkanLayers(registry).Evidence!;

        Assert.AreEqual(new VulkanLayerRegistration(RegistryRoot.CurrentUser, RegistryView.Registry64, ours, Enabled: true, ManifestThere: true, Fits64: false, Fits32: true), layers[0]);
        Assert.AreEqual(new VulkanLayerRegistration(RegistryRoot.LocalMachine, RegistryView.Registry64, @"C:\Program Files\ReShade\ReShade64.json", Enabled: false, ManifestThere: false, Fits64: true, Fits32: false), layers[1]);
        Assert.AreEqual(new VulkanLayerRegistration(RegistryRoot.LocalMachine, RegistryView.Registry32, @"C:\Program Files\ReShade\reshade.JSON", Enabled: false, ManifestThere: false, Fits64: true, Fits32: true), layers[2]);
        Assert.HasCount(3, layers);
    }

    [TestMethod]
    public void A_layer_s_bits_come_from_its_file_name_not_from_the_folders_above_it()
    {
        FakeRegistry registry = new FakeRegistry().Machine(Layers, @"C:\x64\ReShade32.json", 0);

        VulkanLayerRegistration layer = MachineFacts.VulkanLayers(registry).Evidence!.Single();

        Assert.IsFalse(layer.Fits64);
        Assert.IsTrue(layer.Fits32);
    }
}
