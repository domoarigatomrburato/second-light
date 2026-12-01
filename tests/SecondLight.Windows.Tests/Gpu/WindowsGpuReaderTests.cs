using SecondLight.Core.Gpu;
using SecondLight.Windows.Gpu;
using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Gpu;

/// <summary>What the machine's real DXGI, System32 and registry say about its graphics. Runs on Windows only.</summary>
[TestClass]
public sealed class WindowsGpuReaderTests
{
    // The PCI vendor id DXGI gives Microsoft's own adapters, the Basic Render Driver among them.
    private const int MicrosoftVendor = 0x1414;

    private static readonly string _nvapi = Path.Join(Environment.SystemDirectory, "nvapi64.dll");

    private readonly GpuReading _reading = new WindowsGpuReader(new WindowsRegistry()).Read();

    [TestMethod]
    public void Dxgi_lists_the_adapters_each_with_a_vendor_and_a_description()
    {
        Assert.IsNotEmpty(_reading.Adapters);
        foreach (GraphicsAdapter adapter in _reading.Adapters)
        {
            Assert.AreNotEqual(0, adapter.VendorId, adapter.Description);
            Assert.IsFalse(string.IsNullOrWhiteSpace(adapter.Description));
        }
    }

    /// <remarks>
    /// On a machine without a graphics card (the CI runner) DXGI lists the Basic Render Driver twice: once unflagged, for the
    /// basic display adapter that drives the screen, and once flagged software, for WARP. Microsoft's vendor id never counts
    /// as a card's either way.
    /// </remarks>
    [TestMethod]
    public void The_basic_render_driver_is_flagged_software_and_only_microsofts_adapters_are()
    {
        string adapters = string.Join("; ", _reading.Adapters);

        Assert.Contains(new GraphicsAdapter(MicrosoftVendor, "Microsoft Basic Render Driver", Software: true), _reading.Adapters, adapters);
        Assert.IsTrue(_reading.Adapters.Where(adapter => adapter.Software).All(adapter => adapter.VendorId == MicrosoftVendor), adapters);
    }

    [TestMethod]
    public void The_driver_version_is_read_only_where_nvapi64_is_installed() =>
        Assert.AreEqual(File.Exists(_nvapi), _reading.NvapiFileVersion is not null, _reading.NvapiFileVersion);

    [TestMethod]
    public void A_file_version_reads_as_four_dotted_numbers()
    {
        string? version = WindowsGpuReader.NvapiFileVersion(Path.Join(Environment.SystemDirectory, "kernel32.dll"));

        Assert.IsNotNull(version);
        Assert.HasCount(4, version.Split('.'));
        Assert.IsTrue(version.Split('.').All(part => int.TryParse(part, out _)), version);
    }

    [TestMethod]
    public void A_missing_file_has_no_version() =>
        Assert.IsNull(WindowsGpuReader.NvapiFileVersion(Path.Join(Environment.SystemDirectory, "second-light-no-such.dll")));

    [TestMethod]
    public void The_display_class_lists_its_entries_each_with_a_description()
    {
        Assert.IsNotEmpty(_reading.DisplayClass);
        Assert.IsTrue(_reading.DisplayClass.All(entry => !string.IsNullOrWhiteSpace(entry.Description)), string.Join("; ", _reading.DisplayClass));
    }
}
