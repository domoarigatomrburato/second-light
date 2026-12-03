using SecondLight.Core.Library;

namespace SecondLight.Core.Tests.Library;

/// <summary>
/// Whether a folder the executable walk listed is there, answered from the listing as <see cref="Directory.Exists"/> would
/// answer on the folder listed: the names are exact, so a case-sensitive folder's are told apart. The folders are not on disk.
/// </summary>
[TestClass]
public sealed class ListedFoldersTests
{
    private static readonly string _folder = Path.Join(Path.GetTempPath(), $"listed-{Guid.NewGuid():N}");

    [TestMethod]
    public void Two_subfolders_that_differ_only_in_case_are_both_there()
    {
        ListedFolders listed = new();

        listed.Add(_folder, [("Data", false), ("data", false)]);

        Assert.IsTrue(listed.Exists(Path.Join(_folder, "Data")));
        Assert.IsTrue(listed.Exists(Path.Join(_folder, "data")));
    }

    [TestMethod]
    public void A_name_listed_in_another_case_is_asked_of_the_disk()
    {
        ListedFolders listed = new();

        listed.Add(_folder, [("game_data", false)]);

        Assert.IsFalse(listed.Exists(Path.Join(_folder, "Game_Data")));
    }

    [TestMethod]
    public void A_listed_link_is_there_only_when_it_leads_to_a_folder()
    {
        ListedFolders listed = new();

        listed.Add(_folder, [("alpha_Data", true)]);

        Assert.IsFalse(listed.Exists(Path.Join(_folder, "alpha_Data")));
    }
}
