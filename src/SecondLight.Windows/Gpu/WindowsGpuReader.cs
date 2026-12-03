using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using SecondLight.Core.Gpu;
using SecondLight.Core.Platform;
using Windows.Win32;
using Windows.Win32.Graphics.Dxgi;

namespace SecondLight.Windows.Gpu;

/// <summary>
/// Reads the graphics adapters from DXGI (<c>CreateDXGIFactory1</c>, <c>EnumAdapters1</c>, <c>GetDesc1</c>), the file
/// version of System32's <c>nvapi64.dll</c>, and the display-class entries from the registry. When DXGI cannot be started
/// the adapter list is empty and the display class stands in, as <see cref="GpuFacts"/> expects.
/// </summary>
/// <remarks>
/// DXGI goes through CsWin32's classic COM interop (<c>[ComImport]</c> interfaces), which needs the runtime's built-in COM
/// marshalling: the release is a single-file, self-contained publish, neither trimmed nor NativeAOT (self-update.md).
/// </remarks>
/// <param name="registry">The machine's registry, read for the display class.</param>
/// <param name="systemFolder">Windows' <c>System32</c> folder, full, where <c>nvapi64.dll</c> is.</param>
public sealed class WindowsGpuReader(IRegistry registry, string systemFolder) : IGpuReader
{
    // The display adapters' device class, in the machine's own view.
    private const RegistryRoot ClassRoot = RegistryRoot.LocalMachine;
    private const RegistryView ClassView = RegistryView.Registry64;
    private const string DisplayClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    /// <inheritdoc/>
    public GpuReading Read() => new(Adapters(), FileVersion(Path.Join(systemFolder, "nvapi64.dll")), DisplayClass());

    /// <summary>The file version of <paramref name="path"/> as four dotted numbers; null when it is missing or carries none.</summary>
    internal static string? FileVersion(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return info is { FileMajorPart: 0, FileMinorPart: 0, FileBuildPart: 0, FilePrivatePart: 0 }
                ? null
                : string.Create(CultureInfo.InvariantCulture, $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    // The adapters DXGI lists, software ones flagged; none when DXGI cannot be started (NotSupportedException: the runtime's
    // COM support is off). DXGI lists every adapter and then answers "not found"; a description is a fixed buffer ended by a
    // null.
    private static List<GraphicsAdapter> Adapters()
    {
        List<GraphicsAdapter> adapters = [];
        try
        {
            if (PInvoke.CreateDXGIFactory1(out IDXGIFactory1 factory).Failed)
            {
                return adapters;
            }

            try
            {
                for (uint index = 0; factory.EnumAdapters1(index, out IDXGIAdapter1 adapter).Succeeded; index++)
                {
                    if (Describe(adapter) is { } described)
                    {
                        adapters.Add(described);
                    }
                }
            }
            finally
            {
                _ = Marshal.FinalReleaseComObject(factory);
            }
        }
        catch (Exception e) when (e is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException or NotSupportedException)
        {
            adapters.Clear();
        }

        return adapters;
    }

    // One adapter, released here; null when it cannot be described, and the others are still listed.
    private static GraphicsAdapter? Describe(IDXGIAdapter1 adapter)
    {
        try
        {
            DXGI_ADAPTER_DESC1 desc = adapter.GetDesc1();
            return new((int)desc.VendorId, desc.Description.ToString(), desc.Flags.HasFlag(DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE));
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            _ = Marshal.FinalReleaseComObject(adapter);
        }
    }

    // Each entry is a four-digit subkey (0000, 0001, ...); the class key's other subkeys, such as Properties, are not
    // entries.
    private List<DisplayClassEntry> DisplayClass()
    {
        string? Value(string entry, string name) => registry.ReadString(ClassRoot, ClassView, $@"{DisplayClassKey}\{entry}", name);

        return
        [
            .. from entry in registry.SubKeyNames(ClassRoot, ClassView, DisplayClassKey)
               where entry.Length == 4 && entry.All(char.IsAsciiDigit)
               let description = Value(entry, "DriverDesc")
               where description is not null
               select new DisplayClassEntry(description, Value(entry, "DriverVersion")),
        ];
    }
}
