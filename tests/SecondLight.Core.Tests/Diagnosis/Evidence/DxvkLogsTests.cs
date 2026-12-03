using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;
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

        IReadOnlyList<DxvkLog> logs = DxvkLogs.Read(tree.Root, "GTAIV.exe", _installed).Evidence!;

        CollectionAssert.AreEqual((string[])["GTAIV_dxgi.log", "GTAIV_d3d9.log"], logs.Select(log => log.Name).ToArray());
        Assert.AreEqual(LogAge.BeforeInstall, logs[0].Age);
        Assert.AreEqual(LogAge.SinceInstall, logs[1].Age);
        Assert.AreEqual(_installed.AddMinutes(3), logs[1].LastWrite);
        Assert.IsTrue(logs.All(log => log.Presence == FilePresence.Present));
    }

    [TestMethod]
    public void Without_an_install_time_a_log_is_undated_and_without_an_executable_there_is_none()
    {
        using var tree = GameTree.Of(new TreeFile("Game_d3d11.log") { Content = "x"u8.ToArray(), Modified = _installed.AddYears(-1) }, TreeFile.Text("_d3d11.log", "no stem"));

        Assert.AreEqual(LogAge.Undated, DxvkLogs.Read(tree.Root, "Game.exe", null).Evidence!.Single().Age);
        Assert.IsEmpty(DxvkLogs.Read(tree.Root, "", _installed).Evidence!);
    }

    [TestMethod]
    public void A_log_whose_presence_cannot_be_checked_is_not_taken_for_none()
    {
        using var tree = GameTree.Of(new TreeFile("held/Game_d3d11.log") { Content = "x"u8.ToArray(), Modified = _installed.AddMinutes(3) });
        Access.Deny(tree.PathOf("held"));

        DxvkLog log = DxvkLogs.Read(tree.PathOf("held"), "Game.exe", _installed).Evidence!.Single(log => log.Name == "Game_d3d11.log");

        // Unknown where the drive refuses to say, with no time; on Windows, whose deny leaves a file's attributes readable, there.
        Assert.AreNotEqual(FilePresence.Absent, log.Presence);
        Assert.AreEqual(log.Presence == FilePresence.Unknown, log.LastWrite is null);
    }
}
