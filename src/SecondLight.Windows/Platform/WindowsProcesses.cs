using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.System.Threading;

namespace SecondLight.Windows.Platform;

/// <summary>
/// The running processes, each with its image path read by <c>QueryFullProcessImageName</c> through a handle opened with
/// the limited query right only, which Windows grants for most processes of other users and for protected ones.
/// </summary>
public sealed class WindowsProcesses : IProcesses
{
    // The longest path Windows allows, in characters.
    private const int MaxPath = 32_767;

    /// <inheritdoc/>
    public IReadOnlyList<RunningProcess> List()
    {
        Process[] processes = Process.GetProcesses();
        char[] buffer = new char[MaxPath];
        try
        {
            return [.. processes.Select(process => new RunningProcess(process.Id, ImagePath(process.Id, buffer)))];
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    /// <summary>The full Win32 path of a process's executable; null when the process cannot be opened, has gone, or has no image file.</summary>
    private static string? ImagePath(int id, char[] buffer)
    {
        using SafeFileHandle process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)id);
        if (process.IsInvalid)
        {
            return null;
        }

        uint length = (uint)buffer.Length;
        return PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length)
            ? new string(buffer, 0, (int)length)
            : null;
    }
}
