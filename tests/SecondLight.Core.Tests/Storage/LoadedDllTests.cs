using System.Runtime.InteropServices;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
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
    private string _dll = "";
    private nint _loaded;

    private CancellationToken Ct => testContext.CancellationToken;

    // A system DLL with few imports, copied into the game folder under a proxy's name and loaded by this process.
    [TestInitialize]
    public void Load()
    {
        _dll = _tree.PathOf("dxgi.dll");
        File.Copy(Path.Join(Environment.SystemDirectory, "version.dll"), _dll);
        _loaded = NativeLibrary.Load(_dll);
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
        string backup = _dll + InstallNames.BackupSuffix;

        await HostFiles.Disk.MoveAsync(_dll, backup, Ct);

        Assert.IsFalse(File.Exists(_dll));
        Assert.IsTrue(File.Exists(backup));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_held_aside_frees_its_name_for_the_new_file()
    {
        await HostFiles.Disk.MoveAsync(_dll, _dll + InstallNames.HeldSuffix, Ct);

        await HostFiles.WriteAsync(_dll, "ours", over: false, Ct);

        Assert.AreEqual("ours", await File.ReadAllTextAsync(_dll, Ct));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_cannot_be_deleted_and_the_delete_fails_as_held()
    {
        FileHeldException held = await Assert.ThrowsExactlyAsync<FileHeldException>(() => HostFiles.Disk.DeleteAsync(_dll, Ct));

        HostFiles.AssertHeld(held.InnerException!, sharing: false);
        Assert.IsTrue(File.Exists(_dll));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_loaded_dll_cannot_be_replaced_by_a_rename_over_it_and_the_replace_fails_as_held()
    {
        string ours = _tree.Plant(TreeFile.Text("dxgi.dll" + TestFiles.TemporarySuffix, "ours"));

        FileHeldException held = await Assert.ThrowsExactlyAsync<FileHeldException>(() => HostFiles.Disk.ReplaceAsync(ours, _dll));

        HostFiles.AssertHeld(held.InnerException!, sharing: false);
        Assert.IsTrue(File.Exists(ours));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void A_loaded_dll_cannot_be_opened_for_writing_and_the_refusal_reads_as_held()
    {
        Exception refused = HostFiles.Refusal(() => new FileStream(_dll, FileMode.Open, FileAccess.Write, FileShare.ReadWrite).Dispose());

        HostFiles.AssertHeld(refused, sharing: true);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void The_lock_check_names_a_loaded_dll_in_use() =>
        CollectionAssert.AreEqual(new[] { new HeldFile(_dll, HeldReason.InUse) }, FileLocks.Held([_dll]).ToArray());
}
