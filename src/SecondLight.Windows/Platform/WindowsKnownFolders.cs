using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace SecondLight.Windows.Platform;

/// <summary>
/// The machine's well-known folders as the shell knows them (<c>SHGetKnownFolderPath</c>): Downloads has no
/// <see cref="Environment.SpecialFolder"/>, and the shell's answer follows a folder the person moved.
/// </summary>
public static class WindowsKnownFolders
{
    /// <summary>The known folders the tool reads; a folder the shell cannot give is null.</summary>
    public static HostFolders Read() => new(
        Known(PInvoke.FOLDERID_ProgramData),
        Known(PInvoke.FOLDERID_LocalAppData),
        Known(PInvoke.FOLDERID_RoamingAppData),
        Known(PInvoke.FOLDERID_ProgramFiles),
        Known(PInvoke.FOLDERID_ProgramFilesX86),
        Known(PInvoke.FOLDERID_Desktop),
        Known(PInvoke.FOLDERID_Downloads),
        Known(PInvoke.FOLDERID_Documents));

    // The folder's path; null when the shell has none (a folder the machine does not set, or that it cannot create).
    private static string? Known(Guid folder)
    {
        // The handle frees the shell's copy of the path, which it allocates even when it fails.
        HRESULT result = PInvoke.SHGetKnownFolderPath(folder, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, null, out CoTaskMemFreePWSTRSafeHandle path);
        using (path)
        {
            return result.Succeeded ? path.DangerousValue.ToString() : null;
        }
    }
}
