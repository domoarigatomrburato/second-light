using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// Acting on a game through the service, each job built as a process builds it: an install the view then reads as installed,
/// and an uninstall that leaves the game folder as before, byte for byte; plans with a Vulkan layer or a graphics preference,
/// which the service's shared places let through, and their uninstall; an uninstall from the record alone; a recovery.
/// </summary>
[TestClass]
public sealed class GameJobTests(TestContext testContext)
{
    // The game's own files under names the bridge route backs up and edits; no proxy DLL, which it would refuse.
    private static readonly TreeFile[] _ownFiles = [.. GameFolders.OwnFiles.Where(file => file.Path != "dxgi.dll")];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_install_reads_as_installed_and_its_uninstall_leaves_the_folder_as_before()
    {
        using ServiceBed bed = new(testContext, _ownFiles);
        TreeSnapshot before = bed.Folder();

        GameView installed = await bed.CommitAsync(RouteId.Bridge, Ct);
        _ = await bed.UninstallAsync(installed.Entry, Ct);

        Assert.IsTrue(installed.Installed);
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_plan_registering_the_vulkan_layer_installs_and_its_uninstall_takes_it_back()
    {
        using ServiceBed bed = new(testContext, TreeFile.Bytes("Game.exe", ServiceBed.Executable("vulkan-1.dll")));
        TreeSnapshot before = bed.Folder();

        _ = await bed.CommitAsync(RouteId.Bridge, Ct);
        string registered = bed.Fakes.User.Snapshot();
        await bed.UninstallAsync(Ct);

        Assert.Contains("ReShade64.json", registered);
        Assert.AreEqual("", bed.Fakes.User.Snapshot());
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task A_plan_setting_the_graphics_preference_installs_and_its_uninstall_takes_it_back()
    {
        using ServiceBed bed = new(testContext);
        bed.Fakes.TwoCards();
        TreeSnapshot before = bed.Folder();

        _ = await bed.CommitAsync(RouteId.Bridge, Ct);
        string preferred = bed.Fakes.User.Snapshot();
        await bed.UninstallAsync(Ct);

        Assert.Contains("Game.exe", preferred);
        Assert.AreEqual("", bed.Fakes.User.Snapshot());
        before.AssertSame(bed.Folder());
    }

    [TestMethod]
    public async Task An_uninstall_works_from_the_record_alone_once_the_executable_is_gone()
    {
        using ServiceBed bed = new(testContext, _ownFiles);
        TreeSnapshot before = bed.Folder();
        GameView installed = await bed.CommitAsync(RouteId.Bridge, Ct);
        File.Delete(Path.Join(bed.Root, "Game.exe"));

        UninstallFinished outcome = await bed.UninstallAsync(installed.Entry, Ct);

        Assert.IsFalse(outcome.WithoutRecord);
        Assert.AreEqual("removed: Game.exe", before.Difference(bed.Folder()));
    }

    [TestMethod]
    public async Task An_uninstall_finds_the_record_in_a_subfolder_once_the_executable_there_is_gone()
    {
        using ServiceBed bed = new(testContext, TreeFile.Bytes("Binaries/Win64/Game.exe", ServiceBed.Executable("d3d12.dll")));
        TreeSnapshot before = bed.Folder();
        GameView installed = await bed.CommitAsync(RouteId.Bridge, Ct);
        File.Delete(Path.Join(bed.Root, "Binaries", "Win64", "Game.exe"));

        GameView gone = await bed.ReadAsync(Ct);
        UninstallFinished outcome = await bed.UninstallAsync(gone.Entry, Ct);

        Assert.AreEqual(installed.InstallFolder, gone.InstallFolder);
        Assert.IsFalse(outcome.WithoutRecord);
        Assert.AreEqual("removed: Binaries/Win64/Game.exe", before.Difference(bed.Folder()));
    }

    [TestMethod]
    public async Task A_recovery_finishes_an_install_a_crash_left_open()
    {
        using ServiceCrash crash = await ServiceCrash.FreshInstallAsync(testContext, RouteId.Bridge, survives: 2);

        InstallOutcome? recovered = await crash.Service.Service().RecoverAsync(crash.Game.Entry, Ct);

        Assert.AreEqual(InstallState.Installing, crash.Game.Record?.State);
        Assert.IsNull(recovered);
        Assert.IsNull((await crash.Service.ReadAsync(Ct)).Record);
        crash.Before.AssertSame(crash.Service.Folder());
    }

    [TestMethod]
    public async Task The_layer_files_no_registration_needs_are_deleted()
    {
        using ServiceBed bed = new(testContext);
        string library = Path.Join(SharedPlaces.LayerFolderOf(bed.Host.Folders), "ReShade64.dll");
        TestFiles.Plant(library, "a layer left behind");

        await bed.Service().CleanUpLayerFilesAsync(Ct);

        Assert.IsFalse(File.Exists(library));
    }
}
