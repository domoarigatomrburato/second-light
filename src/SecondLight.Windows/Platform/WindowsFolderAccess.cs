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
        if (!Directory.Exists(folder))
        {
            return FolderAccess.Missing;
        }

        // Backup semantics is what opens a folder; it bypasses the access list only with the backup privilege enabled, which
        // an ordinary or elevated token holds disabled.
        using SafeFileHandle handle = PInvoke.CreateFile(
            folder,
            (uint)Write,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS,
            null);
        if (!handle.IsInvalid)
        {
            return FolderAccess.Writable;
        }

        // Gone since the test above: missing, not denied.
        return (WIN32_ERROR)Marshal.GetLastPInvokeError() is WIN32_ERROR.ERROR_FILE_NOT_FOUND or WIN32_ERROR.ERROR_PATH_NOT_FOUND
            ? FolderAccess.Missing
            : FolderAccess.Denied;
    }
}
