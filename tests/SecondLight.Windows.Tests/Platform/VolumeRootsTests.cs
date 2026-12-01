using SecondLight.Windows.Platform;

namespace SecondLight.Windows.Tests.Platform;

/// <summary>How an image path in the kernel's form is put back in the form a game folder is written in.</summary>
[TestClass]
public sealed class VolumeRootsTests
{
    private static readonly VolumeRoots _roots = new(
    [
        new(@"\Device\HarddiskVolume1", @"C:\"),
        new(@"\Device\HarddiskVolume10", @"D:\"),
        new(@"\Device\HarddiskVolume3", @"C:\Games\Fast\"),
    ]);

    [TestMethod]
    public void A_path_on_a_lettered_volume_starts_with_its_letter() =>
        Assert.AreEqual(@"C:\Windows\System32\csrss.exe", _roots.Win32Path(@"\Device\HarddiskVolume1\Windows\System32\csrss.exe"));

    [TestMethod]
    public void A_path_on_a_volume_mounted_in_a_folder_starts_with_that_folder() =>
        Assert.AreEqual(@"C:\Games\Fast\Game\game.exe", _roots.Win32Path(@"\Device\HarddiskVolume3\Game\game.exe"));

    [TestMethod]
    public void A_device_is_not_taken_for_another_whose_name_it_begins() =>
        Assert.AreEqual(@"D:\Game\game.exe", _roots.Win32Path(@"\Device\HarddiskVolume10\Game\game.exe"));

    [TestMethod]
    public void A_device_is_matched_ignoring_case() =>
        Assert.AreEqual(@"C:\Game\game.exe", _roots.Win32Path(@"\device\harddiskvolume1\Game\game.exe"));

    [TestMethod]
    public void A_path_on_a_network_share_is_a_unc_path() =>
        Assert.AreEqual(@"\\server\share\Game\game.exe", _roots.Win32Path(@"\Device\Mup\server\share\Game\game.exe"));

    [TestMethod]
    public void A_path_on_a_mapped_network_drive_drops_the_redirectors_own_components() =>
        Assert.AreEqual(
            @"\\server\share\Game\game.exe",
            _roots.Win32Path(@"\Device\Mup\;LanmanRedirector\;Z:000000000001a2b3\server\share\Game\game.exe"));

    [TestMethod]
    public void A_path_on_a_volume_with_no_mount_point_has_no_win32_form() =>
        Assert.IsNull(_roots.Win32Path(@"\Device\HarddiskVolume7\Game\game.exe"));

    [TestMethod]
    public void A_name_that_is_not_a_device_path_has_no_win32_form()
    {
        Assert.IsNull(_roots.Win32Path("Registry"));
        Assert.IsNull(_roots.Win32Path(@"\Device\HarddiskVolume1"));
    }
}
