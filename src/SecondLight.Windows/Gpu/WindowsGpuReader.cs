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
public sealed class WindowsGpuReader(IRegistry registry) : IGpuReader
{
    /// <summary>The display adapters' device class.</summary>
    private const string DisplayClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    /// <inheritdoc/>
    public GpuReading Read() => new(Adapters(), NvapiFileVersion(Path.Join(Environment.SystemDirectory, "nvapi64.dll")), DisplayClass());

    /// <summary>The adapters DXGI lists, software ones flagged; none when DXGI cannot be started.</summary>
    private static IReadOnlyList<GraphicsAdapter> Adapters()
    {
        try
        {
            if (PInvoke.CreateDXGIFactory1(out IDXGIFactory1 factory).Failed)
            {
                return [];
            }

            try
            {
                return [.. Enumerate(factory)];
            }
            finally
            {
                _ = Marshal.FinalReleaseComObject(factory);
            }
        }
        catch (Exception e) when (e is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
        {
            return [];
        }
    }

    /// <summary>The file version of <paramref name="path"/> as four dotted numbers; null when it is missing or carries none.</summary>
    internal static string? NvapiFileVersion(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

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

    // DXGI lists every adapter and then answers "not found". A description is a fixed buffer ended by a null.
    private static IEnumerable<GraphicsAdapter> Enumerate(IDXGIFactory1 factory)
    {
        for (uint index = 0; factory.EnumAdapters1(index, out IDXGIAdapter1 adapter).Succeeded; index++)
        {
            try
            {
                DXGI_ADAPTER_DESC1 desc = adapter.GetDesc1();
                yield return new((int)desc.VendorId, desc.Description.ToString(), desc.Flags.HasFlag(DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE));
            }
            finally
            {
                _ = Marshal.FinalReleaseComObject(adapter);
            }
        }
    }

    // Each entry is a four-digit subkey; the class also holds a "Properties" key, which users may not open.
    private List<DisplayClassEntry> DisplayClass() =>
    [
        .. registry.SubKeyNames(RegistryRoot.LocalMachine, RegistryView.Registry64, DisplayClassKey)
            .Where(name => name.Length == 4 && name.All(char.IsAsciiDigit))
            .Select(name => DisplayClassKey + "\\" + name)
            .Select(key => registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry64, key, "DriverDesc") is { } description
                ? new DisplayClassEntry(description, registry.ReadString(RegistryRoot.LocalMachine, RegistryView.Registry64, key, "DriverVersion"))
                : null)
            .OfType<DisplayClassEntry>(),
    ];
}
