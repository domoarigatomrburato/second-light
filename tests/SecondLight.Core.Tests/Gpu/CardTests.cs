using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Gpu;
using SecondLight.Core.Tests.Diagnosis.Corpus;
using static SecondLight.Core.Tests.Gpu.GpuReadings;

namespace SecondLight.Core.Tests.Gpu;

/// <summary>The card's name says its architecture and whether DLSS can run on it.</summary>
[TestClass]
public sealed partial class CardTests
{
    // The distinct cards of the report corpus, each with the sm its report printed ("NVIDIA GeForce RTX 4070 Ti (sm_89), driver 616.92").
    public static IEnumerable<object[]> ReportedCards() =>
        ReportCorpus.Names
            .Select(name => ReportedCard().Match(ReportReader.Parse(ReportCorpus.Report(name)).Header.Gpu ?? ""))
            .Where(match => match.Success)
            .DistinctBy(match => match.Groups["name"].Value, StringComparer.Ordinal)
            .Select(match => new object[] { match.Groups["name"].Value, int.Parse(match.Groups["sm"].Value, CultureInfo.InvariantCulture) });

    [TestMethod]
    public void The_report_corpus_is_read() => Assert.HasCount(33, ReportedCards().ToList());

    [TestMethod]
    [DynamicData(nameof(ReportedCards))]
    public void Every_card_in_the_reports_gets_the_architecture_its_report_printed(string name, int sm)
    {
        GpuFacts facts = Facts(Card(name));

        Assert.AreEqual(new GpuCard(name, sm, HasTensorCores: true), facts.Card);
        Assert.IsNotNull(facts.Card!.Family);
        Assert.IsNull(facts.Refusal);
    }

    [TestMethod]
    [DataRow("NVIDIA GeForce RTX 5080", "full speed; a game still needs the add-on to ask for neural rendering")]
    [DataRow("NVIDIA GeForce RTX 4070", "works; expect a moderate frame-time cost")]
    [DataRow("NVIDIA GeForce RTX 3060", "heavy: roughly half your fps at full model resolution")]
    [DataRow("NVIDIA GeForce RTX 2070 Super", "very heavy on RTX 20: measured on an RTX 2070 Super at 1080p, neural rendering took a D3D11 game from 170 fps to 12 and Control")]
    public void Each_rtx_family_is_told_what_dlss_5_costs_on_it(string name, string cost)
    {
        GpuCard card = Facts(Card(name)).Card!;

        Assert.StartsWith(cost, card.NeuralCost);
    }

    [TestMethod]
    public void An_architecture_newer_than_rtx_50_is_told_what_rtx_50_costs() =>
        Assert.StartsWith("full speed", new GpuCard("NVIDIA GeForce RTX 6080", 130, HasTensorCores: true).NeuralCost);

    [TestMethod]
    [DataRow("NVIDIA GeForce GTX 1660 SUPER")]
    [DataRow("NVIDIA GeForce GTX 1080")]
    [DataRow("NVIDIA GeForce RTX 9999 Hypothetical")]
    public void A_card_without_tensor_cores_or_of_an_unknown_architecture_is_told_no_cost(string name) =>
        Assert.IsNull(Facts(Card(name)).Card!.NeuralCost);

    [TestMethod]
    [DataRow("NVIDIA RTX 2000 Ada Generation", 89, "RTX 40 (Ada Lovelace)")]
    [DataRow("NVIDIA RTX 5000 Ada Generation", 89, "RTX 40 (Ada Lovelace)")]
    [DataRow("NVIDIA RTX PRO 6000 Blackwell Workstation Edition", 120, "RTX 50 (Blackwell)")]
    [DataRow("NVIDIA RTX A4000", 86, "RTX 30 (Ampere)")]
    [DataRow("Quadro RTX 4000", 75, "RTX 20 / GTX 16 (Turing)")]
    [DataRow("TITAN RTX", 75, "RTX 20 / GTX 16 (Turing)")]
    [DataRow("NVIDIA GeForce RTX 2060", 75, "RTX 20 / GTX 16 (Turing)")]
    public void A_workstation_or_rtx_card_runs_on_its_architecture(string name, int sm, string family)
    {
        GpuFacts facts = Facts(Card(name));

        Assert.AreEqual(new GpuCard(name, sm, HasTensorCores: true), facts.Card);
        Assert.AreEqual(family, facts.Card!.Family);
        Assert.IsNull(facts.Refusal);
    }

    [TestMethod]
    [DataRow("NVIDIA GeForce GTX 1650")]
    [DataRow("GTX 1660 SUPER")]
    [DataRow("GeForce MX450")]
    [DataRow("NVIDIA GeForce MX550")]
    [DataRow("NVIDIA T1000")]
    [DataRow("NVIDIA T400 4GB")]
    [DataRow("Quadro T2000")]
    public void A_turing_card_without_tensor_cores_keeps_sm_75_and_is_refused(string name)
    {
        GpuFacts facts = Facts(Card(name));

        Assert.AreEqual(new GpuCard(name, 75, HasTensorCores: false), facts.Card);
        Assert.AreEqual(new NoTensorCores(name), facts.Refusal);
        string explanation = facts.Refusal!.Explain();
        StringAssert.StartsWith(explanation, name, StringComparison.Ordinal);
        StringAssert.Contains(explanation, "no tensor cores", StringComparison.Ordinal);
        StringAssert.Contains(explanation, "RTX 20 or newer", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("NVIDIA GeForce GTX 1080 Ti", 61)]
    [DataRow("NVIDIA GeForce GTX 1060 6GB", 61)]
    [DataRow("NVIDIA GeForce GTX 980", null)]
    [DataRow("NVIDIA GeForce GTX 750 Ti", null)]
    [DataRow("NVIDIA GeForce GT 1030", null)]
    [DataRow("NVIDIA GeForce GT 730", null)]
    public void A_card_older_than_turing_is_refused(string name, int? sm)
    {
        GpuFacts facts = Facts(Card(name));

        Assert.AreEqual(new GpuCard(name, sm, HasTensorCores: false), facts.Card);
        Assert.AreEqual(new OlderThanRtx20(name), facts.Refusal);
        string explanation = facts.Refusal!.Explain();
        StringAssert.StartsWith(explanation, name, StringComparison.Ordinal);
        StringAssert.Contains(explanation, "RTX 20 or newer", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("NVIDIA GeForce RTX 6090")]
    [DataRow("NVIDIA Graphics Device")]
    public void An_nvidia_name_the_table_cannot_read_is_never_refused(string name)
    {
        GpuFacts facts = Facts(Card(name));

        Assert.AreEqual(new GpuCard(name, null, null), facts.Card);
        Assert.IsNull(facts.Card!.Family);
        Assert.AreEqual(GpuVendor.Nvidia, facts.Vendor);
        Assert.IsNull(facts.Refusal);
    }

    [TestMethod]
    public void A_pascal_card_has_an_architecture_but_no_family() =>
        Assert.IsNull(Facts(Card("NVIDIA GeForce GTX 1080 Ti")).Card!.Family);

    [GeneratedRegex(@"^(?<name>.+) \(sm_(?<sm>\d+)\)")]
    private static partial Regex ReportedCard();
}
