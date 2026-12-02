using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// RTX 40 multi-frame generation on a ReShade route (routes.md, "Frame generation"): the unlock with its loader under the first
/// free name the executable imports, or beside a loader already there, and the loader's ini merged.
/// </summary>
[TestClass]
public sealed class MfgPlanTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_unlock_goes_into_plugins_and_the_loader_under_the_first_name_the_executable_imports()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Version, KnownFiles.Winmm]);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place version.dll, place version.ini", plan.Group(MfgBeds.Group));
        Assert.AreEqual(
            "[GlobalSets]\nLoadPlugins = 1\nLoadFromScriptsOnly = 1\nLoadExtraPlugins = RTX40MFG.asi\nDontLoadFromDllMain = 0\nForceEntryPointHook = 0\n",
            plan.Text("version.ini"));
        Assert.Contains("the game's own DLSS Frame Generation must be on", plan.Notes());
        Assert.Contains("research software", plan.Notes());
    }

    [TestMethod]
    public async Task The_loaders_own_ini_written_whole_is_recorded_as_a_config_file()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Version]);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(EntryClass.Config, plan.ClassOf("version.ini"));
    }

    [TestMethod]
    public async Task A_name_somebody_else_holds_is_passed_over()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8, KnownFiles.Version], TreeFile.Bytes(KnownFiles.Dinput8, GameFolders.Dll("another mod")));

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place version.dll, place version.ini", plan.Group(MfgBeds.Group));
    }

    [TestMethod]
    public async Task On_an_RE_Engine_game_dinput8_is_REFrameworks()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8, KnownFiles.Winmm]).ReEngine();

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place winmm.dll, place winmm.ini", plan.Group(MfgBeds.Group));
        Assert.AreEqual("place dinput8.dll", plan.Group("Placing REFramework"));
    }

    [TestMethod]
    public async Task The_loaders_own_ini_is_merged_byte_exact()
    {
        const string Ini = "; my loader\r\n[GlobalSets]\r\nLoadPlugins=0\r\nUseD3D9On12=1\r\n\r\n[Other]\r\nKeep=me";
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8], TreeFile.Text("dinput8.ini", Ini));
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        Assert.AreEqual(
            "; my loader\r\n[GlobalSets]\r\nLoadPlugins=1\r\nUseD3D9On12=1\r\nLoadFromScriptsOnly = 1\r\nLoadExtraPlugins = RTX40MFG.asi\r\nDontLoadFromDllMain = 0\r\nForceEntryPointHook = 0\r\n\r\n[Other]\r\nKeep=me",
            bed.Bed.Read("dinput8.ini"));
    }

    [TestMethod]
    public async Task The_loaders_own_ini_comes_back_byte_for_byte_on_uninstall()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8], TreeFile.Text("dinput8.ini", "[GlobalSets]\r\nLoadPlugins=0\r\n[Other]\r\nKeep=me"));

        await bed.AssertUninstallRestoresAsync(RouteId.Native, Ct, "dinput8.ini");
    }

    [TestMethod]
    public async Task A_loader_already_reading_plugins_takes_the_unlock_and_no_second_loader_goes_in()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8, KnownFiles.Version], MfgBeds.ForeignLoader(KnownFiles.Version));

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock, plan.Group(MfgBeds.Group));
        Assert.Contains("a loader is already here as version.dll", plan.Notes());
    }

    [TestMethod]
    public async Task An_asi_of_ours_says_no_loader_of_somebody_elses_is_there()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8]);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));
        await bed.WriteAsync(KnownFiles.Version, GameFolders.Dll("the game's own"), Ct);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place dinput8.dll, place dinput8.ini", plan.Group(MfgBeds.Group));
    }

    [TestMethod]
    public async Task A_loader_under_a_name_the_game_does_not_import_is_never_reused()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Winmm], MfgBeds.ForeignLoader(KnownFiles.Version));

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place winmm.dll, place winmm.ini", plan.Group(MfgBeds.Group));
    }

    [TestMethod]
    public async Task Our_own_loader_from_the_previous_install_is_renewed_rather_than_another_reused()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8, KnownFiles.Version]);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));
        await bed.WriteAsync(KnownFiles.Version, GameFolders.Dll("Cyber Engine Tweaks"), Ct);
        await bed.WriteAsync("plugins/cyber_engine_tweaks.asi", GameFolders.Dll("CET"), Ct);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock + ", place dinput8.dll, place dinput8.ini", plan.Group(MfgBeds.Group));
    }
}
