using System.Runtime.InteropServices;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Storage;

/// <summary>
/// A DLL a running process loaded, as a game or its launcher holds the proxy beside it: what the install's backup by rename,
/// its hold until commit and its lock check rely on. Windows only: no other host maps a loaded image that way.
/// </summary>
[TestClass]
public sealed class LoadedDllTests(TestContext testContext) : IDisposable
{
    private readonly GameTree _tree = new();
    private nint _loaded;

    private CancellationToken Ct => testContext.CancellationToken;

    // A system DLL with few imports, copied into the game folder under a proxy's name and loaded by this process.
    private string LoadedDll
    {
        get
        {
            string path = _tree.PathOf("dxgi.dll");
            File.Copy(Path.Join(Environment.SystemDirectory, "version.dll"), path);
            _loaded = NativeLibrary.Load(path);
            return path;
        }
    }

    public void Dispose()
    {
        if (_loaded != 0)
        {
            NativeLibrary.Free(_loaded);
        }

        _tree.Dispose();
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_can_be_renamed_aside_so_its_backup_is_a_rename()
    {
        string dll = LoadedDll;
        string backup = dll + InstallNames.BackupSuffix;

        await WindowsProbes.Disk.MoveAsync(dll, backup, Ct);

        Assert.IsFalse(File.Exists(dll));
        Assert.IsTrue(File.Exists(backup));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_held_aside_frees_its_name_for_the_new_file()
    {
        string dll = LoadedDll;
        await WindowsProbes.Disk.MoveAsync(dll, dll + InstallNames.HeldSuffix, Ct);

        await WindowsProbes.WriteAsync(dll, "ours", over: false, Ct);

        Assert.AreEqual("ours", await File.ReadAllTextAsync(dll, Ct));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_cannot_be_deleted_and_the_delete_fails_as_held()
    {
        string dll = LoadedDll;

        FileHeldException held = await Assert.ThrowsExactlyAsync<FileHeldException>(() => WindowsProbes.Disk.DeleteAsync(dll, Ct));

        Assert.IsTrue(File.Exists(dll), WindowsProbes.Describe(held.InnerException));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_cannot_be_replaced_by_a_rename_over_it_and_the_replace_fails_as_held()
    {
        string dll = LoadedDll;
        string ours = _tree.Add(TreeFile.Text("dxgi.dll.ic-1234-0123abcd.tmp", "ours")).PathOf("dxgi.dll.ic-1234-0123abcd.tmp");

        FileHeldException held = await Assert.ThrowsExactlyAsync<FileHeldException>(() => WindowsProbes.Disk.ReplaceAsync(ours, dll));

        Assert.IsTrue(File.Exists(ours), WindowsProbes.Describe(held.InnerException));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void A_loaded_dll_cannot_be_opened_for_writing_and_the_refusal_reads_as_held()
    {
        string dll = LoadedDll;

        Exception refused = Assert.Throws<Exception>(() => new FileStream(dll, FileMode.Open, FileAccess.Write, FileShare.ReadWrite).Dispose());

        Assert.IsTrue(HeldFileRetry.IsHeld(refused), WindowsProbes.Describe(refused));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void The_lock_check_names_a_loaded_dll_in_use()
    {
        string dll = LoadedDll;

        CollectionAssert.AreEqual(new[] { new HeldFile(dll, HeldReason.InUse) }, FileLocks.Held([dll]).ToArray());
    }
}
