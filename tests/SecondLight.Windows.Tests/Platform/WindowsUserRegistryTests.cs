using Microsoft.Win32;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>Reads and writes under a key of the current user's real registry that each test owns and deletes. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsUserRegistryTests
{
    private const string Root = @"Software\second-light-tests";

    private readonly WindowsUserRegistry _registry = new();
    private readonly string _key = $@"{Root}\{Guid.NewGuid():N}";

    [TestCleanup]
    public void DeleteKey()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
        try
        {
            Registry.CurrentUser.DeleteSubKey(Root, throwOnMissingSubKey: false);
        }
        catch (InvalidOperationException)
        {
            // Another test's key is still there; the last cleanup removes the root.
        }
    }

    [TestMethod]
    public void Setting_a_value_creates_its_key_and_reads_back()
    {
        _registry.SetDword(_key, "Count", 7);
        _registry.SetString(_key, "Name", "C:\\Games\\Foo\\foo.exe");

        Assert.AreEqual(7, _registry.ReadDword(_key, "Count"));
        Assert.AreEqual("C:\\Games\\Foo\\foo.exe", _registry.ReadString(_key, "Name"));
        Assert.AreEqual("Count,Name", string.Join(',', _registry.ValueNames(_key).Order(StringComparer.Ordinal)));
    }

    [TestMethod]
    public void A_value_is_written_with_the_kind_asked_for()
    {
        _registry.SetDword(_key, "Count", 1);
        _registry.SetString(_key, "Name", "1");

        using RegistryKey key = Registry.CurrentUser.OpenSubKey(_key)!;
        Assert.AreEqual(RegistryValueKind.DWord, key.GetValueKind("Count"));
        Assert.AreEqual(RegistryValueKind.String, key.GetValueKind("Name"));
    }

    [TestMethod]
    public void A_value_of_another_type_reads_as_null()
    {
        _registry.SetDword(_key, "Count", 1);
        _registry.SetString(_key, "Name", "1");

        Assert.IsNull(_registry.ReadString(_key, "Count"));
        Assert.IsNull(_registry.ReadDword(_key, "Name"));
    }

    [TestMethod]
    public void A_missing_key_or_value_reads_as_empty()
    {
        Assert.IsEmpty(_registry.ValueNames(_key));
        Assert.IsNull(_registry.ReadDword(_key, "Count"));
        Assert.IsNull(_registry.ReadString(_key, "Name"));

        _registry.SetDword(_key, "Count", 1);
        Assert.IsNull(_registry.ReadString(_key, "Name"));
    }

    [TestMethod]
    public void Deleting_a_value_removes_it_and_a_missing_one_is_deleted_already()
    {
        _registry.SetDword(_key, "Count", 1);

        _registry.DeleteValue(_key, "Count");
        _registry.DeleteValue(_key, "Count");
        _registry.DeleteValue(_key + @"\no such key", "Count");

        Assert.IsNull(_registry.ReadDword(_key, "Count"));
        Assert.IsEmpty(_registry.ValueNames(_key));
    }

    [TestMethod]
    public void Deleting_the_last_value_of_a_key_deletes_the_key_it_leaves_empty()
    {
        _registry.SetString(_key, "Name", "1");

        _registry.DeleteValue(_key, "Name");

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_key);
        Assert.IsNull(key);
    }

    [TestMethod]
    public void A_key_left_with_another_value_or_a_subkey_stays()
    {
        _registry.SetString(_key, "Name", "1");
        _registry.SetString(_key, "Other", "2");
        _registry.SetString(_key + @"\child", "Name", "3");

        _registry.DeleteValue(_key, "Name");
        Assert.AreEqual("2", _registry.ReadString(_key, "Other"));
        _registry.DeleteValue(_key, "Other");

        Assert.AreEqual("3", _registry.ReadString(_key + @"\child", "Name"));
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_key);
        Assert.IsNotNull(key);
        Assert.AreEqual(0, key.ValueCount);
    }
}
