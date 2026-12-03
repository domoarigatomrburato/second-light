using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Records;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// NVIDIA's files in the download cache, hashed once for every game an update runs on: the same file is not read again, one of
/// another length or written again is.
/// </summary>
[TestClass]
public sealed class GatheredFactsTests(TestContext testContext)
{
    private const string Name = "nvngx_dlss.dll";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_same_file_is_hashed_once()
    {
        using var tree = GameTree.Of(TreeFile.Text(Name, "first"));
        GatheredFacts known = new();
        FileFacts first = await known.OfAsync(tree.PathOf(Name), Ct);

        FileFacts again = await known.OfAsync(tree.PathOf(Name), Ct);

        Assert.AreSame(first, again);
    }

    [TestMethod]
    public async Task A_file_of_another_length_is_hashed_again()
    {
        using var tree = GameTree.Of(TreeFile.Text(Name, "first"));
        GatheredFacts known = new();
        FileFacts first = await known.OfAsync(tree.PathOf(Name), Ct);
        DateTime written = File.GetLastWriteTimeUtc(tree.PathOf(Name));
        await File.WriteAllTextAsync(tree.PathOf(Name), "longer", Ct);
        File.SetLastWriteTimeUtc(tree.PathOf(Name), written);

        FileFacts again = await known.OfAsync(tree.PathOf(Name), Ct);

        Assert.AreNotEqual(first.Sha256, again.Sha256);
    }

    [TestMethod]
    public async Task A_file_written_again_at_the_same_length_is_hashed_again()
    {
        using var tree = GameTree.Of(TreeFile.Text(Name, "first"));
        GatheredFacts known = new();
        FileFacts first = await known.OfAsync(tree.PathOf(Name), Ct);
        DateTime written = File.GetLastWriteTimeUtc(tree.PathOf(Name));
        await File.WriteAllTextAsync(tree.PathOf(Name), "other", Ct);
        File.SetLastWriteTimeUtc(tree.PathOf(Name), written.AddMinutes(1));

        FileFacts again = await known.OfAsync(tree.PathOf(Name), Ct);

        Assert.AreNotEqual(first.Sha256, again.Sha256);
    }
}
