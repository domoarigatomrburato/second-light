using SecondLight.Core.Diagnosis;

namespace SecondLight.Core.Tests.Diagnosis;

/// <summary>The finding catalogue: ids and texts.</summary>
[TestClass]
public sealed class FindingCatalogueTests
{
    [TestMethod]
    public void Ids_are_unique_well_formed_and_found_by_id()
    {
        CatalogueTexts.AssertIds(FindingCatalogue.All.Select(kind => kind.Id));
        CollectionAssert.AreEqual(FindingCatalogue.All.ToArray(), FindingCatalogue.All.Select(kind => FindingCatalogue.Get(kind.Id)).ToArray());
    }

    [TestMethod]
    public void Every_finding_has_its_own_text_numbered_from_zero() =>
        CatalogueTexts.AssertTextsMatch(FindingCatalogue.All.Select(kind => kind.TextId), "Finding.");

    [TestMethod]
    public void A_title_is_filled_with_as_many_values_as_it_numbers()
    {
        FindingKind addon = FindingCatalogue.Get("reshade.addon-loaded");

        Assert.AreEqual("ReShade loaded the add-on DLSS 5 Feed.", addon.Text("DLSS 5 Feed"));
        Assert.ThrowsExactly<ArgumentException>(() => addon.Text());
    }

    [TestMethod]
    public void An_unknown_id_is_refused() =>
        Assert.ThrowsExactly<KeyNotFoundException>(() => FindingCatalogue.Get("reshade.never-heard-of"));
}
