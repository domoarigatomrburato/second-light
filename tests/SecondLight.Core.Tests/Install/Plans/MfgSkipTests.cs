using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// When the RTX 40 multi-frame generation unlock cannot go in, the install carries on without it and says so; with the box off
/// an unlock an earlier install placed is taken out; uninstall leaves the folder as it was.
/// </summary>
[TestClass]
public sealed class MfgSkipTests(TestContext testContext)
{
    // Every file the unlock with its loader places.
    private static readonly string[] _unlock = [.. MfgBeds.UnlockPaths, KnownFiles.Dinput8, "dinput8.ini"];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task An_executable_importing_none_of_the_names_skips_the_unlock_with_a_warning()
    {
        using PlanBed bed = MfgBeds.Game([]);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("", plan.Group(MfgBeds.Group));
        Assert.Contains("RTX 40 multi-frame generation was not installed: Game.exe imports none of dinput8.dll, version.dll, winmm.dll", plan.Warnings());
        Assert.Contains("RTX 40 multi-frame generation: not installed", string.Join(" | ", plan.Header.Skipped));
    }

    [TestMethod]
    public async Task Every_imported_name_held_by_somebody_else_skips_the_unlock_with_a_warning()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Winmm], TreeFile.Bytes(KnownFiles.Winmm, GameFolders.Dll("the game's own")));

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("", plan.Group(MfgBeds.Group));
        Assert.Contains("winmm.dll beside the executable belongs to the game or another mod", plan.Warnings());
    }

    [TestMethod]
    [DataRow(ComponentIds.Mfg)]
    [DataRow(ComponentIds.AsiLoader)]
    public async Task A_release_that_could_not_be_gathered_skips_the_unlock_with_its_reason(string failed)
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8]);
        bed.Files.Fail(failed, "the release changed its layout");

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual("", plan.Group(MfgBeds.Group));
        Assert.Contains("not installed: the release changed its layout", plan.Warnings());
    }

    [TestMethod]
    public async Task With_the_box_off_the_unlock_an_earlier_install_placed_is_taken_out()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8]);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));
        Assert.IsTrue(bed.Bed.Exists(MfgBeds.UnlockPaths[1]));

        bed.Settings = RouteSettings.Default;
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        string[] left = [.. _unlock.Where(bed.Bed.Exists)];
        Assert.IsEmpty(left);
    }

    [TestMethod]
    public async Task The_unlock_is_installed_and_uninstall_leaves_the_folder_as_it_was()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Version], TreeFile.Text("version.ini", "[GlobalSets]\r\nLoadPlugins=0\r\n"));

        await bed.AssertUninstallRestoresAsync(RouteId.Native, Ct, "version.ini");
    }

    [TestMethod]
    public async Task The_loader_is_placed_from_Ultimate_ASI_Loaders_package()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8]);

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        CollectionAssert.AreEqual(CachedComponents.Bytes(ComponentIds.AsiLoader, KnownFiles.Dinput8), bed.Bed.Bytes(KnownFiles.Dinput8));
    }
}
