using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>A runtime's version as read and shown, and when a file is behind NVIDIA's newest.</summary>
[TestClass]
public sealed class RuntimeVersionTests(TestContext testContext)
{
    [TestMethod]
    [DataRow("310.8.0.0", "310.8.0")]
    [DataRow("3.7.20.0", "3.7.20")]
    [DataRow("310.8.0.1", "310.8.0.1")]
    [DataRow("310.0.0.0", "310.0.0")]
    public async Task A_version_is_shown_without_a_zero_fourth_part(string stamped, string shown)
    {
        using var tree = GameTree.Of(TreeFile.Bytes("nvngx_dlss.dll", new TestPe(TestPe.Amd64).WithVersion(new VersionBlock(stamped)).ToBytes()));

        GameRuntimeFiles read = await GameRuntimeFilesReader.ReadAsync(tree.Root, tree.Root, [], testContext.CancellationToken);

        Assert.AreEqual(shown, read.Files.Single().Version);
    }

    [TestMethod]
    [DataRow("310.9.0", "310.10.0")]
    [DataRow("310.1.0", "310.10.0")]
    [DataRow("3.7.20", "310.4.0")]
    [DataRow("310.4.0", "310.4.0.1")]
    public void A_lower_version_is_behind_compared_as_numbers(string version, string newest)
    {
        Assert.IsTrue(RuntimeVersions.IsBehind(version, newest));
        Assert.IsFalse(RuntimeVersions.IsBehind(newest, version), "a higher version is current: a newer preview is never downgraded");
    }

    [TestMethod]
    [DataRow("310.4.0", "310.4.0")]
    [DataRow("310.4.0", "310.4.0.0")]
    public void An_equal_version_is_current(string version, string newest) =>
        Assert.IsFalse(RuntimeVersions.IsBehind(version, newest));

    [TestMethod]
    public void A_file_stamped_like_NVIDIAs_current_file_is_current_though_lower_than_the_tag()
    {
        RuntimeStamps newest = new("v310.9.1", new Dictionary<RuntimeFamily, string> { [RuntimeFamily.SuperResolution] = "310.4.0" });

        Assert.IsFalse(RuntimeVersions.IsBehind("310.4.0", newest.VersionOf(RuntimeFamily.SuperResolution)));
        Assert.AreEqual("310.9.1 (NVIDIA SDK)", newest.Label);
    }

    [TestMethod]
    public void The_empty_version_is_never_behind() => Assert.IsFalse(RuntimeVersions.IsBehind("", "310.4.0"));

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void No_newest_for_the_family_is_never_behind(string? newest) => Assert.IsFalse(RuntimeVersions.IsBehind("3.7.20", newest));

    [TestMethod]
    public void Only_the_three_runtimes_build_families_are_runtime_families()
    {
        Assert.AreEqual(RuntimeFamily.FrameGeneration, RuntimeFamilies.Of(BuildFamily.Dlssg));
        Assert.IsNull(RuntimeFamilies.Of(BuildFamily.Dlssnr), "neural rendering is not one of the runtimes the update keeps current");
    }
}
