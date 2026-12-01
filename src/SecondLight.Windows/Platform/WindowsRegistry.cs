using System.Security;
using Microsoft.Win32;
using SecondLight.Core.Platform;
using CoreView = SecondLight.Core.Platform.RegistryView;
using Win32View = Microsoft.Win32.RegistryView;

namespace SecondLight.Windows.Platform;

/// <summary>
/// Reads the machine's and the user's hives through <see cref="Registry"/>, in the view asked for. A key
/// that is missing or cannot be opened reads as empty, a value of another type as null: nothing here throws for what the
/// registry holds.
/// </summary>
public sealed class WindowsRegistry : IRegistry
{
    /// <inheritdoc/>
    public IReadOnlyList<string> SubKeyNames(RegistryRoot root, CoreView view, string path) => Read(root, view, path, key => key.GetSubKeyNames(), []);

    /// <inheritdoc/>
    public string? ReadString(RegistryRoot root, CoreView view, string path, string name) => Read(root, view, path, key => key.GetValue(name) as string, null);

    /// <inheritdoc/>
    public IReadOnlyList<string> ValueNames(RegistryRoot root, CoreView view, string path) => Read(root, view, path, key => key.GetValueNames(), []);

    /// <inheritdoc/>
    public int? ReadDword(RegistryRoot root, CoreView view, string path, string name) => Read(root, view, path, key => key.GetValue(name) as int?, null);

    private static T Read<T>(RegistryRoot root, CoreView view, string path, Func<RegistryKey, T> read, T missing)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(root == RegistryRoot.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, Win32ViewOf(view));
            using RegistryKey? key = hive.OpenSubKey(path);
            return key is null ? missing : read(key);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or ArgumentException)
        {
            // A key deleted while read, one this user may not open, or a path no key can have.
            return missing;
        }
    }

    private static Win32View Win32ViewOf(CoreView view) => view == CoreView.Registry32 ? Win32View.Registry32 : Win32View.Registry64;
}
