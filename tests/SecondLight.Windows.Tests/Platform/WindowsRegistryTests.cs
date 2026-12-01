using SecondLight.Core.Platform;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>Reads of the machine's real registry, in both views. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsRegistryTests
{
    private const string CurrentVersion = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string Missing = @"SOFTWARE\second-light-tests\no such key";

    private readonly WindowsRegistry _registry = new();

    [TestMethod]
    [DataRow(RegistryView.Registry64)]
    [DataRow(RegistryView.Registry32)]
    public void Windows_own_version_key_reads_in_either_view(RegistryView view)
    {
        Assert.IsFalse(string.IsNullOrEmpty(_registry.ReadString(RegistryRoot.LocalMachine, view, CurrentVersion, "ProductName")));
        Assert.Contains("ProductName", _registry.ValueNames(RegistryRoot.LocalMachine, view, CurrentVersion));
    }

    [TestMethod]
    public void A_dword_reads_as_its_number() =>
        Assert.IsGreaterThanOrEqualTo(10, _registry.ReadDword(RegistryRoot.LocalMachine, RegistryView.Registry64, CurrentVersion, "CurrentMajorVersionNumber") ?? 0);

    [TestMethod]
    public void Each_view_reads_its_own_half_where_32_bit_programs_write()
    {
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion";

        string? view64 = _registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry64, Key, "ProgramFilesDir");
        string? view32 = _registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry32, Key, "ProgramFilesDir");

        Assert.AreEqual(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), view64, StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), view32, StringComparer.OrdinalIgnoreCase);
    }

    [TestMethod]
    public void A_value_of_another_type_reads_as_null()
    {
        Assert.IsNull(_registry.ReadDword(RegistryRoot.LocalMachine, RegistryView.Registry64, CurrentVersion, "ProductName"));
        Assert.IsNull(_registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry64, CurrentVersion, "CurrentMajorVersionNumber"));
    }

    [TestMethod]
    [DataRow(RegistryRoot.LocalMachine)]
    [DataRow(RegistryRoot.CurrentUser)]
    public void A_missing_key_reads_as_empty(RegistryRoot root)
    {
        Assert.IsEmpty(_registry.SubKeyNames(root, RegistryView.Registry64, Missing));
        Assert.IsEmpty(_registry.ValueNames(root, RegistryView.Registry32, Missing));
        Assert.IsNull(_registry.ReadString(root, RegistryView.Registry64, Missing, "Value"));
        Assert.IsNull(_registry.ReadDword(root, RegistryView.Registry64, Missing, "Value"));
    }

    [TestMethod]
    public void A_missing_value_of_a_present_key_reads_as_null()
    {
        Assert.IsNull(_registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry64, CurrentVersion, "no such value"));
        Assert.IsNull(_registry.ReadDword(RegistryRoot.LocalMachine, RegistryView.Registry64, CurrentVersion, "no such value"));
    }

    [TestMethod]
    public void A_key_this_user_may_not_open_reads_as_empty() =>
        Assert.IsEmpty(_registry.SubKeyNames(RegistryRoot.LocalMachine, RegistryView.Registry64, @"SECURITY\Policy"));
}
