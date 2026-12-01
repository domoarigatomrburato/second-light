using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Storage;

/// <summary>
/// A read-only file the install writes over or deletes (install.md, "Writing a file"): Windows refuses both as they are, so
/// the install disk clears the attribute first. Windows only: elsewhere the attribute does not stop a rename or a delete.
/// </summary>
[TestClass]
public sealed class ReadOnlyTargetTests(TestContext testContext) : IDisposable
{
    private readonly GameTree _tree = new();

    private CancellationToken Ct => testContext.CancellationToken;

    public void Dispose() => _tree.Dispose();

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Windows_refuses_a_rename_over_a_read_only_file_and_its_delete()
    {
        string config = Planted("ReShade.ini", readOnly: true);
        string temporary = Planted("ReShade.ini" + TestFiles.TemporarySuffix, readOnly: false);

        Exception renamed = HostFiles.Refusal(() => File.Move(temporary, config, overwrite: true));
        Exception deleted = HostFiles.Refusal(() => File.Delete(config));

        Assert.IsInstanceOfType<UnauthorizedAccessException>(renamed);
        Assert.IsInstanceOfType<UnauthorizedAccessException>(deleted);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_read_only_file_is_replaced_through_the_install_disk_and_stays_read_only()
    {
        string config = Planted("ReShade.ini", readOnly: true);

        await HostFiles.WriteAsync(config, "ours", over: true, Ct);

        Assert.AreEqual("ours", await File.ReadAllTextAsync(config, Ct));
        Assert.IsTrue(File.GetAttributes(config).HasFlag(FileAttributes.ReadOnly));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task A_read_only_file_is_deleted_through_the_install_disk()
    {
        string dll = Planted("dxgi.dll", readOnly: true);

        await HostFiles.Disk.DeleteAsync(dll, Ct);

        Assert.IsFalse(File.Exists(dll));
    }

    private string Planted(string name, bool readOnly) => _tree.Plant(TreeFile.Text(name, "the person's") with { ReadOnly = readOnly });
}
