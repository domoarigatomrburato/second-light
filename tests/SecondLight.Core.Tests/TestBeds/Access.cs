using System.Collections.Concurrent;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>
/// Takes access away from a file or folder for this process, the host's way: Unix file modes, or a deny entry for the
/// current user in Windows' access list. A Unix process with privileges keeps every access, so the test is inconclusive
/// there; on Windows a deny entry binds an administrator too.
/// </summary>
internal static class Access
{
    // The folders given a deny entry and not given back yet: walking every bed's tree to look for one costs too much on Windows.
    private static readonly ConcurrentDictionary<string, bool> _deniedFolders = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Takes every access away from the file or folder at <paramref name="path"/>: as a Unix mode of none, nothing in it can be read, written or listed.</summary>
    public static void Deny(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Acl.Deny(path, Acl.NoAccess, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None);
            if (Directory.Exists(path))
            {
                _deniedFolders[path] = true;
            }

            return;
        }

        SkipWhenPrivileged();
        File.SetUnixFileMode(path, UnixFileMode.None);
    }

    /// <summary>
    /// Takes away creating, renaming and deleting anything in <paramref name="folder"/>, as a Unix folder that is read-only to
    /// its owner; the files there can still be read. Disposing gives it back.
    /// </summary>
    public static IDisposable DenyChanges(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Acl.Deny(folder, Acl.NoNewEntry, InheritanceFlags.None, PropagationFlags.None);
            Acl.Deny(folder, FileSystemRights.Delete, InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly);
            _deniedFolders[folder] = true;
        }
        else
        {
            SkipWhenPrivileged();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        return new Undo(() => Allow(folder));
    }

    /// <summary>Gives the folder at <paramref name="folder"/> and every folder below it that was denied back to this process, so it can be deleted.</summary>
    public static void AllowAll(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            string below = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
            foreach (string denied in _deniedFolders.Keys.Where(path => path.Equals(folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(below, StringComparison.OrdinalIgnoreCase)))
            {
                Allow(denied);
            }

            return;
        }

        Allow(folder);
        foreach (string directory in Directory.EnumerateDirectories(folder))
        {
            if (!new DirectoryInfo(directory).Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                AllowAll(directory);
            }
        }
    }

    // A folder's own access given back, with what it passed on below; a file's deny entry never stops its deletion.
    private static void Allow(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            if (_deniedFolders.TryRemove(folder, out _))
            {
                Acl.Allow(folder);
            }

            return;
        }

        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static void SkipWhenPrivileged()
    {
        if (Environment.IsPrivilegedProcess)
        {
            Assert.Inconclusive("a privileged Unix process keeps every access");
        }
    }

    [SupportedOSPlatform("windows")]
    private static class Acl
    {
        // Every right to read, write or list, and to delete what a folder holds; never the right to delete the entry itself,
        // read its attributes or change its access list, so a bed can still clean up.
        public const FileSystemRights NoAccess = FileSystemRights.ReadData | FileSystemRights.WriteData | FileSystemRights.AppendData
            | FileSystemRights.ExecuteFile | FileSystemRights.ReadExtendedAttributes | FileSystemRights.WriteExtendedAttributes
            | FileSystemRights.DeleteSubdirectoriesAndFiles;

        // A folder that takes no new entry and gives none up.
        public const FileSystemRights NoNewEntry = FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.DeleteSubdirectoriesAndFiles;

        private static SecurityIdentifier CurrentUser
        {
            get
            {
                using var identity = WindowsIdentity.GetCurrent();
                return identity.User!;
            }
        }

        public static void Deny(string path, FileSystemRights rights, InheritanceFlags inheritance, PropagationFlags propagation)
        {
            if (Directory.Exists(path))
            {
                DirectoryInfo directory = new(path);
                DirectorySecurity security = directory.GetAccessControl();
                security.AddAccessRule(new FileSystemAccessRule(CurrentUser, rights, inheritance, propagation, AccessControlType.Deny));
                directory.SetAccessControl(security);
                return;
            }

            FileInfo file = new(path);
            FileSecurity fileSecurity = file.GetAccessControl();
            fileSecurity.AddAccessRule(new FileSystemAccessRule(CurrentUser, rights, AccessControlType.Deny));
            file.SetAccessControl(fileSecurity);
        }

        // Every deny entry of the current user on the folder removed, and with it what it passed on below.
        public static void Allow(string folder)
        {
            DirectoryInfo directory = new(folder);
            DirectorySecurity security = directory.GetAccessControl();
            security.RemoveAccessRuleAll(new FileSystemAccessRule(CurrentUser, FileSystemRights.FullControl, AccessControlType.Deny));
            directory.SetAccessControl(security);
        }
    }

    private sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
