using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace SecondLight.Windows.Platform;

/// <summary>
/// Whether the current user may create files and folders in a folder, asked by opening the folder itself with those rights
/// and closing it at once: nothing is created or changed.
/// </summary>
/// <remarks>
/// The open is the kernel's own access check for this process's token, so it counts what an access-list reading would
/// miss: group membership and deny entries, the integrity level, a UAC-filtered administrator, a read-only volume.
/// <c>GetEffectiveRightsFromAcl</c> answers for a name, not a token, and an <c>AuthzAccessCheck</c> on the access list
/// sees neither the integrity label nor the volume.
/// </remarks>
public sealed class WindowsFolderAccess : IFolderAccess
{
    // Creating files and subfolders: what an install does in the folder. Deleting its own entries again needs the delete
    // right on each, which the folder's "Modify" grants, not the folder's right to delete children, which it does not.
    private const FILE_ACCESS_RIGHTS Write = FILE_ACCESS_RIGHTS.FILE_ADD_FILE | FILE_ACCESS_RIGHTS.FILE_ADD_SUBDIRECTORY;

    /// <inheritdoc/>
    public FolderAccess CanWrite(string folder)
    {
        // Backup semantics is what opens a folder; it bypasses the access list only with the backup privilege enabled, which
        // an ordinary or elevated token holds disabled.
        using SafeFileHandle handle = PInvoke.CreateFile(
            Extended(Path.GetFullPath(folder)),
            (uint)Write,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS,
            null);
        if (!handle.IsInvalid)
        {
            return IsFolder(handle) ? FolderAccess.Writable : FolderAccess.Missing;
        }

        return (WIN32_ERROR)Marshal.GetLastPInvokeError() switch
        {
            WIN32_ERROR.ERROR_FILE_NOT_FOUND or WIN32_ERROR.ERROR_PATH_NOT_FOUND => FolderAccess.Missing,
            // The access check passed; another program's open refused the sharing.
            WIN32_ERROR.ERROR_SHARING_VIOLATION => FolderAccess.Writable,
            // ERROR_ACCESS_DENIED and ERROR_WRITE_PROTECT are the refusals; any other error (a bad name, a drive not ready)
            // is no grant either, so it refuses too.
            _ => FolderAccess.Denied,
        };
    }

    // The path with the prefix that lifts the 260-character limit: \\?\ for a drive path, \\?\UNC\ for a share.
    private static string Extended(string full) =>
        full.StartsWith(@"\\?\", StringComparison.Ordinal) || full.StartsWith(@"\\.\", StringComparison.Ordinal) ? full
        : full.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + full[2..]
        : @"\\?\" + full;

    private static bool IsFolder(SafeFileHandle handle) =>
        PInvoke.GetFileInformationByHandle(handle, out BY_HANDLE_FILE_INFORMATION info)
        && ((FILE_FLAGS_AND_ATTRIBUTES)info.dwFileAttributes).HasFlag(FILE_FLAGS_AND_ATTRIBUTES.FILE_ATTRIBUTE_DIRECTORY);
}
