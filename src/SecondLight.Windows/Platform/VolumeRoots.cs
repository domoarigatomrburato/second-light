using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;

namespace SecondLight.Windows.Platform;

/// <summary>A volume's device in the kernel's namespace and the Win32 path it is reached through, ending in a separator.</summary>
internal readonly record struct VolumeRoot(string Device, string MountPath);

/// <summary>
/// Puts a path in the kernel's form (<c>\Device\HarddiskVolume4\Games\game.exe</c>) back in the Win32 form a game folder
/// is written in: through the machine's drive letters first, then the folders the remaining volumes are mounted in.
/// Paths on a network share come back as UNC paths.
/// </summary>
internal sealed class VolumeRoots(IReadOnlyList<VolumeRoot> roots)
{
    // The device every network redirector's paths go through; a redirector may put its own components, each starting with
    // ';', before the server (\Device\Mup\;LanmanRedirector\;Z:0000\server\share).
    private const string Network = @"\Device\Mup";

    /// <summary>
    /// The machine's devices now: each drive letter's (volumes, and devices no volume list names, such as an encrypted
    /// container's), then each other volume's first folder mount; a volume mounted nowhere is left out.
    /// </summary>
    /// <exception cref="Win32Exception">The volumes or a device could not be read.</exception>
    public static VolumeRoots Read()
    {
        // Read as empty or partial, the table would leave processes without a path and let an install run beside a game.
        List<VolumeRoot> found = [];
        foreach (string drive in Environment.GetLogicalDrives())
        {
            // Only kernel devices: a subst letter names another Win32 path (\??\C:\folder), whose images carry that path.
            if (Device(drive.TrimEnd('\\')) is { } device && device.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase))
            {
                found.Add(new(device, drive));
            }
        }

        foreach (string volume in Volumes())
        {
            // \\?\Volume{guid}\ names its device as Volume{guid}, without the prefix and the final separator.
            string device = Device(volume[4..^1]) ?? throw new Win32Exception();
            if (!found.Exists(root => root.Device.Equals(device, StringComparison.OrdinalIgnoreCase)) && FolderMount(volume) is { } folder)
            {
                found.Add(new(device, folder));
            }
        }

        return new(found);
    }

    /// <summary>The Win32 form of a path in the kernel's form; null when no device of the machine holds it.</summary>
    public string? Win32Path(string kernelPath)
    {
        foreach (VolumeRoot root in roots)
        {
            if (Below(kernelPath, root.Device) is { } rest)
            {
                return string.Concat(root.MountPath, rest);
            }
        }

        if (Below(kernelPath, Network) is not { } share)
        {
            return null;
        }

        while (share.StartsWith(';', StringComparison.Ordinal) && share.IndexOf('\\', StringComparison.Ordinal) is var end and > 0)
        {
            share = share[(end + 1)..];
        }

        return string.Concat(@"\\", share);
    }

    // What follows a device and its separator; null when the path is not on that device.
    private static string? Below(string path, string device) =>
        path.Length > device.Length + 1 && path[device.Length] == '\\' && path.StartsWith(device, StringComparison.OrdinalIgnoreCase)
            ? path[(device.Length + 1)..]
            : null;

    // The first device a DOS device name stands for; null when it names none.
    private static unsafe string? Device(string dosName)
    {
        const int DeviceLength = 1024;
        char* device = stackalloc char[DeviceLength];
        return NativeMethods.QueryDosDevice(dosName, device, DeviceLength) > 0 ? new string(device) : null;
    }

    // Every volume's GUID path (\\?\Volume{guid}\).
    private static unsafe List<string> Volumes()
    {
        const int VolumeNameLength = 64;
        char* volume = stackalloc char[VolumeNameLength];
        nint find = NativeMethods.FindFirstVolume(volume, VolumeNameLength);
        // INVALID_HANDLE_VALUE.
        if (find == -1)
        {
            throw new Win32Exception();
        }

        try
        {
            List<string> volumes = [];
            do
            {
                volumes.Add(new string(volume));
            }
            while (NativeMethods.FindNextVolume(find, volume, VolumeNameLength));

            int error = Marshal.GetLastPInvokeError();
            return error == (int)WIN32_ERROR.ERROR_NO_MORE_FILES ? volumes : throw new Win32Exception(error);
        }
        finally
        {
            _ = NativeMethods.FindVolumeClose(find);
        }
    }

    // A volume's first mount point; null when it is mounted nowhere. Its drive letter, if any, was taken first.
    private static unsafe string? FolderMount(string volume)
    {
        const int NamesLength = 4096;
        char* names = stackalloc char[NamesLength];
        uint length;
        if (!NativeMethods.GetVolumePathNamesForVolumeName(volume, names, NamesLength, &length))
        {
            throw new Win32Exception();
        }

        return new string(names, 0, (int)length).Split('\0', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    }
}
