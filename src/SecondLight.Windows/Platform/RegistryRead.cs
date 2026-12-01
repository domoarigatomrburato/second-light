using Microsoft.Win32;
using Win32View = Microsoft.Win32.RegistryView;

namespace SecondLight.Windows.Platform;

/// <summary>The one way both registry classes read: a key opened read-only in a hive and view, and its values by type.</summary>
internal static class RegistryRead
{
    /// <summary>
    /// What <paramref name="read"/> takes from the key at <paramref name="path"/>; <paramref name="missing"/> when there is no
    /// such key. Throws what the registry API throws for a key that cannot be opened or read.
    /// </summary>
    public static T Key<T>(RegistryHive hive, Win32View view, string path, Func<RegistryKey, T> read, T missing)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using RegistryKey? key = root.OpenSubKey(path);
        return key is null ? missing : read(key);
    }

    /// <summary>A string value; null when it is missing or of another type.</summary>
    public static string? String(RegistryKey key, string name) => key.GetValue(name) as string;

    /// <summary>A DWORD value; null when it is missing or of another type.</summary>
    public static int? Dword(RegistryKey key, string name) => key.GetValue(name) as int?;
}
