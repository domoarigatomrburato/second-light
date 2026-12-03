using SecondLight.Core.Diagnosis;

namespace SecondLight.Core.Tests.Diagnosis;

/// <summary>The finding catalogue: ids and texts.</summary>
[TestClass]
public sealed class FindingCatalogueTests
{
    [TestMethod]
    public void Ids_are_unique_and_well_formed()
    {
        string[] ids = [.. FindingCatalogue.All.Select(kind => kind.Id)];

        Assert.HasCount(ids.Length, ids.Distinct(StringComparer.Ordinal), "an id is listed twice");
        foreach (string id in ids)
        {
            Assert.IsTrue(CatalogueTexts.IsWellFormedId(id), $"{id} is not lowercase words joined by '-' in parts joined by '.'");
            Assert.AreSame(FindingCatalogue.Get(id), FindingCatalogue.All.Single(kind => kind.Id == id));
        }
    }

    [TestMethod]
    public void Every_finding_has_a_text_numbered_from_zero()
    {
        foreach (FindingKind kind in FindingCatalogue.All)
        {
            CatalogueTexts.AssertSentence(kind.TextId);
        }
    }

    [TestMethod]
    public void Every_finding_text_belongs_to_a_finding() =>
        CollectionAssert.AreEquivalent(
            FindingCatalogue.All.Select(kind => kind.TextId).ToArray(),
            CatalogueTexts.IdsStartingWith("Finding.").ToArray(),
            "a Finding.* text with no finding, or a finding with no text");

    [TestMethod]
    public void An_unknown_id_is_refused() =>
        Assert.ThrowsExactly<KeyNotFoundException>(() => FindingCatalogue.Get("reshade.never-heard-of"));
}
