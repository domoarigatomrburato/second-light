using Microsoft.Win32;
using SecondLight.Core.Platform;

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
    public int? ReadDword(string path, string name) => Read(path, key => key.GetValue(name) as int?, null);

    /// <inheritdoc/>
    public string? ReadString(string path, string name) => Read(path, key => key.GetValue(name) as string, null);

    /// <inheritdoc/>
    public void SetDword(string path, string name, int value) => Write(path, name, value, RegistryValueKind.DWord);

    /// <inheritdoc/>
    public void SetString(string path, string name, string value) => Write(path, name, value, RegistryValueKind.String);

    /// <inheritdoc/>
    public void DeleteValue(string path, string name)
    {
        using RegistryKey hive = Hive();
        using RegistryKey? key = hive.OpenSubKey(path, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    private static T Read<T>(string path, Func<RegistryKey, T> read, T missing)
    {
        using RegistryKey hive = Hive();
        using RegistryKey? key = hive.OpenSubKey(path);
        return key is null ? missing : read(key);
    }

    private static void Write(string path, string name, object value, RegistryValueKind kind)
    {
        using RegistryKey hive = Hive();
        using RegistryKey key = hive.CreateSubKey(path, writable: true);
        key.SetValue(name, value, kind);
    }

    private static RegistryKey Hive() => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, Microsoft.Win32.RegistryView.Registry64);
}
