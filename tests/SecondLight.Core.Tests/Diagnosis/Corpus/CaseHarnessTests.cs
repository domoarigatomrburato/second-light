using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>The harness gives the diagnosis what production would read of the folder and the machine a report describes.</summary>
[TestClass]
public sealed class CaseHarnessTests
{
    [TestMethod]
    [DataRow("148", 0, DisplayName = "the model MISSING")]
    [DataRow("211", 1)]
    [DataRow("218", 1)]
    public void A_remix_folder_names_the_runtime_s_model_once_and_nothing_below_the_top_level(string name, int models)
    {
        FolderEvidence folder = CaseEvidence.Of(ReportCorpus.Case(name)).Folder.Evidence!;

        Assert.AreEqual(models, folder.Markers.Count(marker => marker.EndsWith("nvngx_dlssnr.dll", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void The_helper_s_files_below_the_folder_are_no_marker_of_it() =>
        Assert.IsEmpty(ReportCorpus.CaseNames.SelectMany(name => CaseEvidence.Of(ReportCorpus.Case(name)).Folder.Evidence!.Markers).Where(marker => marker.Contains("host64", StringComparison.OrdinalIgnoreCase)));

    [TestMethod]
    public void A_layer_on_the_machine_s_list_for_64_bits_alone_does_not_reach_an_elevated_32_bit_game()
    {
        CaseInputs inputs = ReportReader.Parse(ReportCorpus.Report("063"));
        inputs = inputs with
        {
            Folder = inputs.Folder! with
            {
                Layers = [new("ReShade 64-bit Vulkan layer", "registered (for this user and on the machine's list)"), new("ReShade 32-bit Vulkan layer", "registered (for this user only)")],
            },
        };

        IReadOnlyList<VulkanLayerRegistration> layers = CaseMachine.Of(inputs).VulkanLayers.Evidence!;

        Assert.IsTrue(layers.ReachesElevated(bits32: false));
        Assert.IsFalse(layers.ReachesElevated(bits32: true));
    }
}
