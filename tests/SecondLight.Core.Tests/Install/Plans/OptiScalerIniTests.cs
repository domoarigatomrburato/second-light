using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary><c>OptiScaler.ini</c> as the optiscaler route writes it: only the keys of routes.md's table, every other line kept.</summary>
[TestClass]
public sealed class OptiScalerIniTests(TestContext testContext)
{
    private const string Written = "[Log]\r\nLogToFile=true\r\nLogLevel=2\r\n\r\n[Hotfix]\r\nCheckForUpdate=false\r\n";

    // The frame generation keys, at the file's end.
    private const string FrameGenKeys = "\r\n[FrameGen]\r\nEnabled=true\r\nFGInput=upscaler\r\nFGOutput=fsrfg\r\n\r\n[OptiFG]\r\nHUDFix=true\r\n";

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_new_file_starts_from_the_one_the_package_ships()
    {
        using PlanBed bed = new();

        Assert.AreEqual("; the package's own settings\r\n[DlssNr]\r\nEnabled=true\r\n\r\n" + Written, await IniAsync(bed));
    }

    [TestMethod]
    public async Task Switching_off_OptiScalers_update_check_is_said_in_a_note()
    {
        using PlanBed bed = new();

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.Contains("OptiScaler's own update notice is switched off: this tool keeps the build current", plan.Notes());
    }

    [TestMethod]
    public async Task The_persons_file_keeps_their_comments_keys_and_sections()
    {
        using PlanBed bed = new(TreeFile.Text("OptiScaler.ini", "[DlssNr]\n; my own\nEnabled=false\nWorkingScale=0.5\n\n[Log]\nLogToFile=TRUE\nLogLevel=4\n\n[Custom]\nKey=1\n"));

        Assert.AreEqual(
            "[DlssNr]\n; my own\nEnabled=true\nWorkingScale=0.5\n\n[Log]\nLogToFile=TRUE\nLogLevel=4\n\n[Custom]\nKey=1\n\n[Hotfix]\nCheckForUpdate=false\n",
            await IniAsync(bed));
    }

    [TestMethod]
    public async Task A_log_left_on_auto_gets_level_2()
    {
        using PlanBed bed = new(TreeFile.Text("OptiScaler.ini", "[Log]\r\nLogToFile=false\r\nLogLevel=auto\r\n"));

        Assert.AreEqual("[Log]\r\nLogToFile=true\r\nLogLevel=2\r\n\r\n[DlssNr]\r\nEnabled=true\r\n\r\n[Hotfix]\r\nCheckForUpdate=false\r\n", await IniAsync(bed));
    }

    [TestMethod]
    public async Task A_reinstall_over_the_earlier_file_keeps_what_OptiScaler_changed_in_the_game()
    {
        using PlanBed bed = new();
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));
        string path = bed.Tree.PathOf("OptiScaler.ini");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path, Ct)).Replace("LogLevel=2", "LogLevel=4", StringComparison.Ordinal) + "\r\n[Menu]\r\nScale=1.2\r\n", Ct);

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(RouteId.OptiScaler, Ct));

        Assert.AreEqual(
            "; the package's own settings\r\n[DlssNr]\r\nEnabled=true\r\n\r\n[Log]\r\nLogToFile=true\r\nLogLevel=4\r\n\r\n[Hotfix]\r\nCheckForUpdate=false\r\n\r\n[Menu]\r\nScale=1.2\r\n",
            await File.ReadAllTextAsync(path, Ct));
    }

    [TestMethod]
    public async Task A_build_before_super_resolution_gets_the_dials_its_passes_and_its_placement_unless_set()
    {
        using PlanBed bed = new(TreeFile.Text("OptiScaler.ini", "[DlssNr]\r\nRunBeforeSR=false\r\nPasses=3\r\n"))
        {
            Settings = RouteSettings.Default with
            {
                OptiScalerBuild = OptiScalerBuildKey.Wilsjo2,
                ModelResolution = 50,
                OptiScalerPreset = NeuralPreset.Preset2,
                OptiScalerStyle = NeuralStyle.Natural,
                OverlayKey = 0x24,
            },
        };

        Assert.AreEqual(
            "[DlssNr]\r\nRunBeforeSR=false\r\nPasses=1\r\nEnabled=true\r\nWorkingScale=0.5\r\nPreset=2\r\nStyle=1\r\n\r\n" + Written + "\r\n[Menu]\r\nShortcutKey=0x24\r\n",
            await IniAsync(bed));
    }

    [TestMethod]
    [DataRow(NeuralPasses.Two, "2")]
    [DataRow(NeuralPasses.Three, "3")]
    public async Task The_passes_chosen_are_written(NeuralPasses passes, string written)
    {
        using PlanBed bed = new() { Settings = RouteSettings.Default with { OptiScalerBuild = OptiScalerBuildKey.Janblade, OptiScalerPasses = passes, ModelResolution = 100 } };

        string ini = await IniAsync(bed);

        Assert.Contains($"Passes={written}\r\nRunBeforeSR=true\r\n", ini);
        Assert.Contains("WorkingScale=1.0\r\n", ini);
    }

    [TestMethod]
    public async Task A_Direct3D_12_game_with_FSR_and_no_DLSS_is_redirected_into_DLSS()
    {
        using PlanBed bed = new(TreeFile.Bytes("ffx_fsr2_api_x64.dll", GameFolders.Dll("the game's FSR")));

        string ini = await IniAsync(bed);

        Assert.Contains("\r\n[Upscalers]\r\nDx12Upscaler=dlss\r\n\r\n[Inputs]\r\nEnableFsr2Inputs=true\r\nUseFsr2Inputs=true\r\nEnableFsr3Inputs=true\r\nUseFsr3Inputs=true\r\nEnableFfxInputs=true\r\nUseFfxInputs=true\r\n", ini);
    }

    [TestMethod]
    [DataRow("ffx_fsr2_api_x64.dll", "\r\n[Upscalers]\r\nDx11Upscaler=fsr22_12\r\n\r\n[Inputs]\r\nEnableFsr2Inputs=true\r\nUseFsr2Inputs=true\r\nEnableFsr3Inputs=true\r\nUseFsr3Inputs=true\r\nEnableFfxInputs=true\r\nUseFfxInputs=true\r\nUseFsr2Dx11Inputs=true\r\n")]
    [DataRow("libxess.dll", "\r\n[Upscalers]\r\nDx11Upscaler=fsr22_12\r\n\r\n[Inputs]\r\nEnableXeSSInputs=true\r\n")]
    [DataRow(null, "\r\n[Upscalers]\r\nDx11Upscaler=fsr22_12\r\n")]
    public async Task A_Direct3D_11_game_runs_the_model_on_FSR_2_2_over_Direct3D_12(string? upscaler, string section)
    {
        using PlanBed bed = new PlanBed(upscaler is null ? PlanFolders.GameDlss : TreeFile.Bytes(upscaler, GameFolders.Dll("the game's upscaler"))).Drawing(GraphicsApi.DX11);

        string ini = await IniAsync(bed);

        StringAssert.EndsWith(ini, section, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task The_RTX_40_package_switches_its_unlock_on()
    {
        using PlanBed bed = new() { Settings = RouteSettings.Default with { OptiScalerBuild = OptiScalerBuildKey.Wilsjo2Mfg } };

        StringAssert.EndsWith(await IniAsync(bed), "\r\n[DLSSG]\r\nAdaMfgUnlock=true\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Frame_generation_goes_in_when_the_package_carries_the_FSR_libraries()
    {
        using PlanBed bed = new() { Settings = RouteSettings.Default with { FrameGeneration = true } };

        InstallPlan plan = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        StringAssert.EndsWith(plan.Text("OptiScaler.ini"), FrameGenKeys, StringComparison.Ordinal);
        Assert.DoesNotContain("frame generation", plan.Notes());
    }

    [TestMethod]
    public async Task Without_the_FSR_libraries_the_gathered_plan_drops_the_keys_the_preview_showed_and_says_so()
    {
        using PlanBed bed = new PlanBed(TreeFile.Text("OptiScaler.ini", "[DlssNr]\r\nEnabled=true\r\n")) { Settings = RouteSettings.Default with { FrameGeneration = true } }
            .WithOptiScaler((KnownFiles.OptiScalerDll, GameFolders.Dll("OptiScaler")));

        InstallPlan preview = await bed.PlanAsync(Ct, PreviewFiles.Instance, RouteId.OptiScaler);
        InstallPlan gathered = await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct);

        Assert.AreEqual(preview.Text("OptiScaler.ini"), gathered.Text("OptiScaler.ini") + FrameGenKeys);
        Assert.AreEqual(
            preview.Notes() + " | frame generation: not written, since this OptiScaler build carries no AMD FSR 3.1 frame generation libraries",
            gathered.Notes());
    }

    [TestMethod]
    public async Task The_RTX_40_package_with_frame_generation_is_warned_of_only_when_frame_generation_went_in()
    {
        RouteSettings both = RouteSettings.Default with { OptiScalerBuild = OptiScalerBuildKey.Wilsjo2Mfg, FrameGeneration = true };
        using PlanBed carried = new() { Settings = both };
        using PlanBed missing = new PlanBed { Settings = both }.WithOptiScaler((KnownFiles.OptiScalerDll, GameFolders.Dll("OptiScaler")));

        Assert.AreEqual(
            "frame generation and the wilsjo2-mfg build are both on: FSR 3.1 frame generation leaves the RTX 40 multi-frame unlock nothing to act on",
            (await carried.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Warnings());
        Assert.AreEqual("", (await missing.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Warnings());
    }

    private async Task<string> IniAsync(PlanBed bed) => (await bed.GatheredPlanAsync(RouteId.OptiScaler, Ct)).Text("OptiScaler.ini");
}
