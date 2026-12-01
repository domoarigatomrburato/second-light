using System.Buffers;
using Microsoft.Win32.SafeHandles;
using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.System.Diagnostics.ToolHelp;
using Windows.Win32.System.Threading;

namespace SecondLight.Windows.Platform;

/// <summary>
/// The running processes from one ToolHelp snapshot, each with its image path read by <c>QueryFullProcessImageName</c>
/// through a handle opened with the limited query right only, which Windows grants for most processes of other users and
/// for protected ones.
/// </summary>
public sealed class WindowsProcesses : IProcesses
{
    // The longest path Windows allows, in characters.
    private const int MaxPath = 32_767;

    /// <inheritdoc/>
    public unsafe IReadOnlyList<RunningProcess> List()
    {
        using SafeFileHandle snapshot = PInvoke.CreateToolhelp32Snapshot_SafeHandle(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        if (snapshot.IsInvalid)
        {
            return [];
        }

        char[] buffer = ArrayPool<char>.Shared.Rent(MaxPath);
        try
        {
            List<RunningProcess> processes = [];
            PROCESSENTRY32W entry = new() { dwSize = (uint)sizeof(PROCESSENTRY32W) };
            for (bool more = PInvoke.Process32FirstW(snapshot, ref entry); more; more = PInvoke.Process32NextW(snapshot, ref entry))
            {
                processes.Add(new((int)entry.th32ProcessID, ImagePath(entry.th32ProcessID, buffer)));
            }

            return processes;
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>The full Win32 path of a process's executable; null when the process cannot be opened, has gone, or has no image file.</summary>
    private static string? ImagePath(uint id, char[] buffer)
    {
        using SafeFileHandle process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, id);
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
