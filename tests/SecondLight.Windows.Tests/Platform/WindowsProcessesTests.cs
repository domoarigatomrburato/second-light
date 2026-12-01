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

    // One snapshot for the class: the processes it looks for run all along.
    private static readonly IReadOnlyList<RunningProcess> _processes = new WindowsProcesses().List();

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
        Process[] running = Process.GetProcessesByName("csrss");
        int[] ids = [.. running.Select(process => process.Id)];
        foreach (Process process in running)
        {
            process.Dispose();
        }

        RunningProcess[] listed = [.. _processes.Where(process => ids.Contains(process.Id))];

        Assert.IsNotEmpty(listed);
        foreach (RunningProcess process in listed)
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

    [TestMethod]
    public void A_process_started_through_a_link_is_listed_with_its_final_image()
    {
        string folder = Directory.CreateTempSubdirectory("second-light-processes-").FullName;
        string link = Path.Join(folder, "system");
        try
        {
            _ = Directory.CreateSymbolicLink(link, Environment.SystemDirectory);
            using Process child = Process.Start(new ProcessStartInfo(Path.Join(link, "cmd.exe"), "/c pause") { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true })!;
            try
            {
                RunningProcess listed = new WindowsProcesses().List().Single(process => process.Id == child.Id);

                Assert.AreEqual(Path.Join(Environment.SystemDirectory, "cmd.exe"), listed.ImagePath, StringComparer.OrdinalIgnoreCase);
            }
            finally
            {
                child.Kill();
                child.WaitForExit();
            }
        }
        finally
        {
            // The link goes first, on its own: nothing below it is ever deleted.
            if (Directory.Exists(link))
            {
                Directory.Delete(link);
            }

            Directory.Delete(folder);
        }
    }
}
