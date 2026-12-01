using System.Runtime.InteropServices;

namespace SecondLight.Windows.Platform;

/// <summary>The parts of <c>ntdll.dll</c> and <c>kernel32.dll</c> the process list reads image paths with, with source-generated marshalling.</summary>
internal static unsafe partial class NativeMethods
{
    public const int ProcessIdInformationClass = 88;

    private const string Kernel32 = "kernel32.dll";

    /// <summary>With <see cref="ProcessIdInformationClass"/>: one process's image name, read without a handle to the process.</summary>
    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int NtQuerySystemInformation(int informationClass, void* information, uint length, uint* returnLength);

    [LibraryImport(Kernel32, EntryPoint = "FindFirstVolumeW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint FindFirstVolume(char* volumeName, uint length);

    [LibraryImport(Kernel32, EntryPoint = "FindNextVolumeW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FindNextVolume(nint find, char* volumeName, uint length);

    [LibraryImport(Kernel32)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FindVolumeClose(nint find);

    [LibraryImport(Kernel32, EntryPoint = "QueryDosDeviceW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial uint QueryDosDevice(string deviceName, char* targetPath, uint length);

    [LibraryImport(Kernel32, EntryPoint = "GetVolumePathNamesForVolumeNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetVolumePathNamesForVolumeName(string volumeName, char* pathNames, uint length, uint* returnLength);
}

/// <summary><c>UNICODE_STRING</c>: lengths in bytes, the buffer not necessarily terminated.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct UnicodeString
{
    public ushort Length;
    public ushort MaximumLength;
    public char* Buffer;
}

/// <summary><c>SYSTEM_PROCESS_ID_INFORMATION</c>: the process asked about, and its image name filled into the caller's buffer.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SystemProcessIdInformation
{
    public nint ProcessId;
    public UnicodeString ImageName;
}
