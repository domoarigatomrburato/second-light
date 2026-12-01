using System.Security.AccessControl;
using System.Security.Principal;
using SecondLight.Core.Platform;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>The access check on real folders and access lists. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsFolderAccessTests
{
    private const FileSystemRights NoNewEntry = FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories;

    private readonly WindowsFolderAccess _access = new();
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("second-light-access-");

    [TestCleanup]
    public void DeleteFolder()
    {
        DirectorySecurity security = _folder.GetAccessControl(AccessControlSections.Access);
        security.RemoveAccessRuleAll(new FileSystemAccessRule(CurrentUser(), FileSystemRights.FullControl, AccessControlType.Deny));
        _folder.SetAccessControl(security);
        _folder.Delete(recursive: true);
    }

    [TestMethod]
    public void A_folder_of_the_users_own_is_writable() => Assert.AreEqual(FolderAccess.Writable, _access.CanWrite(_folder.FullName));

    [TestMethod]
    public void A_folder_whose_access_list_denies_the_user_new_entries_is_denied()
    {
        Deny(NoNewEntry);

        Assert.AreEqual(FolderAccess.Denied, _access.CanWrite(_folder.FullName));
    }

    [TestMethod]
    public void Denying_new_files_alone_is_enough_to_be_denied()
    {
        Deny(FileSystemRights.CreateFiles);

        Assert.AreEqual(FolderAccess.Denied, _access.CanWrite(_folder.FullName));
    }

    [TestMethod]
    public void A_missing_folder_is_missing()
    {
        Assert.AreEqual(FolderAccess.Missing, _access.CanWrite(Path.Join(_folder.FullName, "missing")));
        Assert.AreEqual(FolderAccess.Missing, _access.CanWrite(Path.Join(_folder.FullName, "missing", "below")));
    }

    [TestMethod]
    public void A_file_is_not_a_folder()
    {
        string file = Path.Join(_folder.FullName, "game.exe");
        File.WriteAllText(file, "");

        Assert.AreEqual(FolderAccess.Missing, _access.CanWrite(file));
    }

    [TestMethod]
    public void The_check_writes_nothing()
    {
        DateTime before = _folder.LastWriteTimeUtc;

        _ = _access.CanWrite(_folder.FullName);

        _folder.Refresh();
        Assert.IsEmpty(_folder.EnumerateFileSystemInfos());
        Assert.AreEqual(before, _folder.LastWriteTimeUtc);
    }

    private void Deny(FileSystemRights rights)
    {
        DirectorySecurity security = _folder.GetAccessControl(AccessControlSections.Access);
        security.AddAccessRule(new FileSystemAccessRule(CurrentUser(), rights, AccessControlType.Deny));
        _folder.SetAccessControl(security);
    }

    private static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User!;
    }
}
