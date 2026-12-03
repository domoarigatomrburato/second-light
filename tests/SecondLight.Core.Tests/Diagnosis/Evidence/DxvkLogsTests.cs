using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>DXVK's logs beside the game: which there are, and how old.</summary>
[TestClass]
public sealed class DxvkLogsTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void The_executable_s_logs_are_read_with_their_age_and_others_are_not()
    {
        using var tree = GameTree.Of(
            new TreeFile("GTAIV_d3d9.log") { Content = "x"u8.ToArray(), Modified = _installed.AddMinutes(3) },
            new TreeFile("GTAIV_dxgi.log") { Content = "x"u8.ToArray(), Modified = _installed.AddHours(-2) },
            TreeFile.Text("Other_d3d11.log", "another executable's"),
            TreeFile.Text("GTAIV_vulkan.log", "not one DXVK writes"));

        IReadOnlyList<DxvkLog> logs = DxvkLogs.Read(tree.Root, "GTAIV.exe", _installed);

        CollectionAssert.AreEqual((string[])["GTAIV_dxgi.log", "GTAIV_d3d9.log"], logs.Select(log => log.Name).ToArray());
        Assert.IsTrue(logs[0].Stale);
        Assert.IsFalse(logs[1].Stale);
        Assert.AreEqual(_installed.AddMinutes(3), logs[1].LastWrite);
    }

    [TestMethod]
    public void Without_an_install_time_no_log_is_stale_and_without_an_executable_there_is_none()
    {
        using var tree = GameTree.Of(new TreeFile("Game_d3d11.log") { Content = "x"u8.ToArray(), Modified = _installed.AddYears(-1) }, TreeFile.Text("_d3d11.log", "no stem"));

        Assert.IsFalse(DxvkLogs.Read(tree.Root, "Game.exe", null).Single().Stale);
        Assert.IsEmpty(DxvkLogs.Read(tree.Root, "", _installed));
    }
}
