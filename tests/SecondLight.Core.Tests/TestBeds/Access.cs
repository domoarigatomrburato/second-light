using System.Collections.Concurrent;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>
/// Takes access away from a file or folder the host's way: Unix file modes, or a deny entry for the current user in Windows'
/// access list, which binds an administrator too. A privileged Unix process keeps every access, so the test is inconclusive there.
/// </summary>
internal static class Access
{
    // The folders denied and not given back yet. Static, because tests without a bed deny too (ExecutableTestBase's work
    // folder); it holds folders only, so a bed's release never reads the access list of every folder it has.
    private static readonly ConcurrentDictionary<string, bool> _deniedFolders = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Takes every access away from the file or folder at <paramref name="path"/>, and from everything in it.</summary>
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
        if (Opens(path))
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Assert.Inconclusive("this file system or process ignores Unix file modes");
        }
    }

    /// <summary>
    /// Takes away creating, renaming and deleting anything in <paramref name="folder"/>, as a Unix folder read-only to its owner;
    /// disposing gives it back.
    /// </summary>
    public static IDisposable DenyChanges(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Acl.Deny(folder, Acl.NoNewEntry, InheritanceFlags.None, PropagationFlags.None);
            // A rename or delete of an entry needs the delete right on it, or the folder's right to delete its entries.
            Acl.Deny(folder, FileSystemRights.Delete, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly);
            _deniedFolders[folder] = true;
        }
        else
        {
            SkipWhenPrivileged();
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            if (Creates(folder))
            {
                Allow(folder);
                Assert.Inconclusive("this file system or process ignores Unix file modes");
            }
        }

        return new Undo(() => Allow(folder));
    }

    /// <summary>Gives back every folder under <paramref name="root"/> a test denied, and clears read-only files, so the tree can be deleted.</summary>
    public static void Release(string root)
    {
        if (OperatingSystem.IsWindows())
        {
            string below = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
            foreach (string denied in _deniedFolders.Keys.Where(path => path.Equals(root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(below, StringComparison.OrdinalIgnoreCase)))
            {
                Allow(denied);
            }
        }

        Walk(root);
    }

    // Off Windows a folder's mode is given back before it is listed; everywhere a read-only file is made writable.
    private static void Walk(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            Allow(folder);
        }

        foreach (FileSystemInfo entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            if (entry is FileInfo { IsReadOnly: true } file)
            {
                file.IsReadOnly = false;
            }
            else if (entry is DirectoryInfo && !entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                Walk(entry.FullName);
            }
        }
    }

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

    // Whether the file or folder can still be read: the mode just set did not bind.
    private static bool Opens(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                _ = Directory.EnumerateFileSystemEntries(path).Any();
            }
            else
            {
                File.OpenRead(path).Dispose();
            }

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Whether a file can still be made in the folder: the mode just set did not bind.
    private static bool Creates(string folder)
    {
        string probe = Path.Join(folder, ".access-probe");
        try
        {
            File.Create(probe).Dispose();
            File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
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
        // Never the right to delete the entry itself, read its attributes or change its access list: the bed cleans up with them.
        public const FileSystemRights NoAccess = FileSystemRights.ReadData | FileSystemRights.WriteData | FileSystemRights.AppendData
            | FileSystemRights.ExecuteFile | FileSystemRights.ReadExtendedAttributes | FileSystemRights.WriteExtendedAttributes
            | FileSystemRights.DeleteSubdirectoriesAndFiles;

        public const FileSystemRights NoNewEntry = FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.DeleteSubdirectoriesAndFiles;

        private static readonly SecurityIdentifier _currentUser = CurrentUser();

        public static void Deny(string path, FileSystemRights rights, InheritanceFlags inheritance, PropagationFlags propagation) =>
            Change(path, (security, folder) => security.AddAccessRule(folder
                ? new FileSystemAccessRule(_currentUser, rights, inheritance, propagation, AccessControlType.Deny)
                : new FileSystemAccessRule(_currentUser, rights, AccessControlType.Deny)));

        // Removing a folder's deny entries removes what they passed on below.
        public static void Allow(string folder) =>
            Change(folder, (security, _) => security.RemoveAccessRuleAll(new FileSystemAccessRule(_currentUser, FileSystemRights.FullControl, AccessControlType.Deny)));

        private static SecurityIdentifier CurrentUser()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User!;
        }

        // Only the access list is read and written back.
        private static void Change(string path, Action<FileSystemSecurity, bool> change)
        {
            if (Directory.Exists(path))
            {
                DirectoryInfo directory = new(path);
                DirectorySecurity security = directory.GetAccessControl(AccessControlSections.Access);
                change(security, true);
                directory.SetAccessControl(security);
                return;
            }

            FileInfo file = new(path);
            FileSecurity fileSecurity = file.GetAccessControl(AccessControlSections.Access);
            change(fileSecurity, false);
            file.SetAccessControl(fileSecurity);
        }
    }

    private sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
