using System.Security;
using Microsoft.Win32;
using SecondLight.Core.Platform;
using RegistryView = SecondLight.Core.Platform.RegistryView;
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
    public IReadOnlyList<string> SubKeyNames(RegistryRoot root, RegistryView view, string path) => Read(root, view, path, key => key.GetSubKeyNames(), []);

    /// <inheritdoc/>
    public string? ReadString(RegistryRoot root, RegistryView view, string path, string name) => Read(root, view, path, key => RegistryRead.String(key, name), null);

    /// <inheritdoc/>
    public IReadOnlyList<string> ValueNames(RegistryRoot root, RegistryView view, string path) => Read(root, view, path, key => key.GetValueNames(), []);

    /// <inheritdoc/>
    public int? ReadDword(RegistryRoot root, RegistryView view, string path, string name) => Read(root, view, path, key => RegistryRead.Dword(key, name), null);

    private static T Read<T>(RegistryRoot root, RegistryView view, string path, Func<RegistryKey, T> read, T missing)
    {
        try
        {
            return RegistryRead.Key(
                root == RegistryRoot.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine,
                view == RegistryView.Registry32 ? Win32View.Registry32 : Win32View.Registry64,
                path,
                read,
                missing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or ArgumentException)
        {
            // A key deleted while read, one this user may not open, or a path no key can have.
            return missing;
        }
    }
}
