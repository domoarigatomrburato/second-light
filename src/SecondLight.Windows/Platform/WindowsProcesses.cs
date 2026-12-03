using System.Buffers;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.ToolHelp;

namespace SecondLight.Windows.Platform;

/// <summary>
/// The running processes from one ToolHelp snapshot, each with the image path the kernel recorded when it started, read
/// by <c>NtQuerySystemInformation(SystemProcessIdInformation)</c>: no handle to the process is opened, so another user's,
/// an elevated or a protected process reports its image as our own do. The path comes in the kernel's form and is put
/// back in Win32 form through the machine's volumes (<see cref="VolumeRoots"/>), read on the first list and again only
/// when a path lies on a device the table lacks (a drive mounted since).
/// </summary>
public sealed class WindowsProcesses : IProcesses
{
    // The longest path Windows allows, in characters; in bytes it still fits a UNICODE_STRING's length.
    private const int MaxPath = 32_767;

    private VolumeRoots? _volumes;

    /// <inheritdoc/>
    /// <exception cref="Win32Exception">The process list or the machine's volumes could not be read.</exception>
    public unsafe IReadOnlyList<RunningProcess> List()
    {
        // A list that could not be read throws: read as empty, it would say the game is not running and let an install over
        // it through.
        using SafeFileHandle snapshot = PInvoke.CreateToolhelp32Snapshot_SafeHandle(CREATE_TOOLHELP_SNAPSHOT_FLAGS.TH32CS_SNAPPROCESS, 0);
        if (snapshot.IsInvalid)
        {
            throw new Win32Exception();
        }

        bool reread = false;
        char[] buffer = ArrayPool<char>.Shared.Rent(MaxPath);
        try
        {
            List<RunningProcess> processes = [];
            PROCESSENTRY32W entry = new() { dwSize = (uint)sizeof(PROCESSENTRY32W) };
            if (!PInvoke.Process32FirstW(snapshot, ref entry))
            {
                int error = Marshal.GetLastPInvokeError();
                return error == (int)WIN32_ERROR.ERROR_NO_MORE_FILES ? processes : throw new Win32Exception(error);
            }

            do
            {
                string? kernelPath = KernelPath(entry.th32ProcessID, buffer);
                processes.Add(new((int)entry.th32ProcessID, kernelPath is null ? null : Win32Path(kernelPath, ref reread)));
            }
            while (PInvoke.Process32NextW(snapshot, ref entry));

            return processes;
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// The Win32 form of an image path in the kernel's form; null when no device holds it (Registry and Memory Compression
    /// come back as a bare name). The volumes are read on the first list, and again, once per list, for a path on a device
    /// the kept table lacks.
    /// </summary>
    private string? Win32Path(string kernelPath, ref bool reread)
    {
        VolumeRoots? volumes = _volumes;
        string? path = volumes?.Win32Path(kernelPath);
        if (path is not null || reread || (volumes is not null && !kernelPath.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase)))
        {
            return path;
        }

        reread = true;
        _volumes = volumes = VolumeRoots.Read();
        return volumes.Win32Path(kernelPath);
    }

    /// <summary>The image path of a process in the kernel's form; null when the process has gone or has no image file (System, Idle).</summary>
    private static unsafe string? KernelPath(uint id, char[] buffer)
    {
        fixed (char* chars = buffer)
        {
            SystemProcessIdInformation information = new()
            {
                ProcessId = (nint)id,
                ImageName = new() { MaximumLength = MaxPath * sizeof(char), Buffer = chars },
            };
            int status = NativeMethods.NtQuerySystemInformation(
                NativeMethods.ProcessIdInformationClass,
                &information,
                (uint)sizeof(SystemProcessIdInformation),
                null);
            return status == 0 ? new string(chars, 0, information.ImageName.Length / sizeof(char)) : null;
        }
    }
}
