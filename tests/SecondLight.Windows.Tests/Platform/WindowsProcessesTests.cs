using System.Diagnostics;
using SecondLight.Core.Platform;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>The machine's real process list. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsProcessesTests
{
    // The System process's id on every Windows.
    private const int SystemId = 4;

    private readonly IReadOnlyList<RunningProcess> _processes = new WindowsProcesses().List();

    [TestMethod]
    public void The_test_process_is_listed_with_its_own_image_path()
    {
        RunningProcess self = _processes.Single(process => process.Id == Environment.ProcessId);

        Assert.AreEqual(Environment.ProcessPath, self.ImagePath, StringComparer.OrdinalIgnoreCase);
    }

    [TestMethod]
    public void The_system_process_is_listed_without_a_path() =>
        Assert.IsNull(_processes.Single(process => process.Id == SystemId).ImagePath);

    [TestMethod]
    public void A_protected_process_still_reports_its_image()
    {
        string csrss = Path.Join(Environment.SystemDirectory, "csrss.exe");
        int[] ids = [.. Process.GetProcessesByName("csrss").Select(process => process.Id)];

        Assert.IsNotEmpty(ids);
        foreach (RunningProcess process in _processes.Where(process => ids.Contains(process.Id)))
        {
            Assert.AreEqual(csrss, process.ImagePath, StringComparer.OrdinalIgnoreCase);
        }
    }

    [TestMethod]
    public void A_process_started_now_is_listed_with_its_image()
    {
        string cmd = Path.Join(Environment.SystemDirectory, "cmd.exe");
        using Process child = Process.Start(new ProcessStartInfo(cmd, "/c pause") { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true })!;
        try
        {
            RunningProcess listed = new WindowsProcesses().List().Single(process => process.Id == child.Id);

            Assert.AreEqual(cmd, listed.ImagePath, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            child.Kill();
            child.WaitForExit();
        }
    }
}
