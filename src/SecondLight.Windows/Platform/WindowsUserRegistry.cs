using Microsoft.Win32;
using SecondLight.Core.Platform;
using Win32View = Microsoft.Win32.RegistryView;

namespace SecondLight.Windows.Platform;

/// <summary>
/// Reads and writes <c>HKEY_CURRENT_USER</c> in its 64-bit view through <see cref="Registry"/>. A missing
/// key reads as empty; every other failure throws what the registry API throws, as <see cref="IUserRegistry"/> says.
/// </summary>
public sealed class WindowsUserRegistry : IUserRegistry
{
    /// <inheritdoc/>
    public IReadOnlyList<string> ValueNames(string path) => Read(path, key => key.GetValueNames(), []);

    /// <inheritdoc/>
    public int? ReadDword(string path, string name) => Read(path, key => RegistryRead.Dword(key, name), null);

    /// <inheritdoc/>
    public string? ReadString(string path, string name) => Read(path, key => RegistryRead.String(key, name), null);

    /// <inheritdoc/>
    public void SetDword(string path, string name, int value) => Write(path, name, value, RegistryValueKind.DWord);

    /// <inheritdoc/>
    public void SetString(string path, string name, string value) => Write(path, name, value, RegistryValueKind.String);

    /// <inheritdoc/>
    public void DeleteValue(string path, string name)
    {
        using RegistryKey hive = Hive();
        bool empty;
        using (RegistryKey? key = hive.OpenSubKey(path, writable: true))
        {
            if (key is null)
            {
                return;
            }

            key.DeleteValue(name, throwOnMissingValue: false);
            empty = key.ValueCount == 0 && key.SubKeyCount == 0;
        }

        if (empty)
        {
            hive.DeleteSubKey(path, throwOnMissingSubKey: false);
        }
    }

    private static T Read<T>(string path, Func<RegistryKey, T> read, T missing) => RegistryRead.Key(RegistryHive.CurrentUser, Win32View.Registry64, path, read, missing);

    private static void Write(string path, string name, object value, RegistryValueKind kind)
    {
        using RegistryKey hive = Hive();
        using RegistryKey key = hive.CreateSubKey(path, writable: true);
        key.SetValue(name, value, kind);
    }

    private static RegistryKey Hive() => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, Win32View.Registry64);
}
