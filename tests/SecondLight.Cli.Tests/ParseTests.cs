using SecondLight.Core.Routes;

namespace SecondLight.Cli.Tests;

/// <summary>
/// The grammar (cli.md, "The grammar" and the option table) and the reference's parsing bugs not to port: each argument vector
/// and what it parses to.
/// </summary>
[TestClass]
public sealed class ParseTests
{
    private const string Game = @"D:\Games\Game";

    private static CliParse Parse(params string[] arguments) => new CliArguments().Parse(arguments);

    private static CliRequest Request(params string[] arguments)
    {
        CliParse parse = Parse(arguments);
        Assert.IsInstanceOfType<CliRun>(parse, parse.ToString());
        return ((CliRun)parse).Request;
    }

    private static string Errors(params string[] arguments)
    {
        CliParse parse = Parse(arguments);
        Assert.IsInstanceOfType<CliUsageError>(parse, parse.ToString());
        return string.Join("\n", ((CliUsageError)parse).Errors);
    }

    [TestMethod]
    public void A_folder_alone_installs_the_recommendation_with_every_option_at_its_default() =>
        Assert.AreEqual(new CliRequest { Folder = Game, Action = CliAction.Install }, Request(Game));

    [TestMethod]
    public void A_folder_with_spaces_is_one_argument() =>
        Assert.AreEqual(@"D:\Games\My Game", Request(@"D:\Games\My Game").Folder);

    [TestMethod]
    public void Check_and_remove_choose_the_action()
    {
        Assert.AreEqual(CliAction.Check, Request(Game, "--check").Action);
        Assert.AreEqual(CliAction.Remove, Request("--remove", Game).Action);
    }

    [TestMethod]
    public void Check_with_remove_is_an_error() => Assert.Contains("--check and --remove cannot be used together", Errors(Game, "--check", "--remove"));

    [TestMethod]
    [DataRow("native", RouteId.Native)]
    [DataRow("upstream", RouteId.Upstream)]
    [DataRow("optiscaler", RouteId.OptiScaler)]
    [DataRow("renodx", RouteId.Renodx)]
    [DataRow("bridge", RouteId.Bridge)]
    [DataRow("feeder", RouteId.Feeder)]
    [DataRow("standalone", RouteId.Standalone)]
    [DataRow("uplift", RouteId.Uplift)]
    [DataRow("remix", RouteId.Remix)]
    public void Route_takes_each_route_by_its_id(string id, RouteId route) => Assert.AreEqual(route, Request(Game, "--route", id).Route);

    [TestMethod]
    public void A_route_that_is_no_route_is_an_error() => Assert.Contains("neural-upstream", Errors(Game, "--route", "neural-upstream"));

    [TestMethod]
    public void A_folder_called_feeder_beside_route_feeder_keeps_both()
    {
        CliRequest before = Request("feeder", "--route", "feeder");
        CliRequest after = Request("--route", "feeder", "feeder");

        Assert.AreEqual(("feeder", RouteId.Feeder), (before.Folder, before.Route!.Value));
        Assert.AreEqual(("feeder", RouteId.Feeder), (after.Folder, after.Route!.Value));
    }

    [TestMethod]
    public void Route_last_with_no_value_is_an_error() => Assert.Contains("--route", Errors(Game, "--route"));

    [TestMethod]
    public void An_unknown_option_is_an_error_never_ignored() => Assert.Contains("--rotue", Errors(Game, "--rotue", "native"));

    [TestMethod]
    public void A_second_folder_is_an_error() => Assert.Contains(@"D:\Games\Other", Errors(Game, @"D:\Games\Other"));

    [TestMethod]
    public void Dxvk_is_on_off_or_automatic()
    {
        Assert.IsTrue(Request(Game, "--dxvk").Dxvk);
        Assert.IsFalse(Request(Game, "--no-dxvk").Dxvk);
        Assert.IsNull(Request(Game).Dxvk);
    }

    [TestMethod]
    public void Dxvk_with_no_dxvk_is_an_error() => Assert.Contains("--dxvk and --no-dxvk cannot be used together", Errors(Game, "--dxvk", "--no-dxvk"));

    [TestMethod]
    public void The_switches_are_read()
    {
        CliRequest request = Request(Game, "--remix-swap", "--vr", "--no-gpu-pref", "--feed-helper");

        Assert.IsTrue(request.RemixSwap && request.Vr && request.NoGpuPreference && request.FeedHelper);
    }

    [TestMethod]
    [DataRow("y4my4my4m", OptiScalerBuildKey.Y4my4my4m)]
    [DataRow("wilsjo2", OptiScalerBuildKey.Wilsjo2)]
    [DataRow("wilsjo2-mfg", OptiScalerBuildKey.Wilsjo2Mfg)]
    [DataRow("janblade", OptiScalerBuildKey.Janblade)]
    [DataRow("jlrouzies", OptiScalerBuildKey.Jlrouzies)]
    [DataRow("Wilsjo2-MFG", OptiScalerBuildKey.Wilsjo2Mfg)]
    public void Opti_build_takes_each_build_by_its_key_in_any_case(string key, OptiScalerBuildKey build) =>
        Assert.AreEqual(build, Request(Game, "--route", "optiscaler", "--opti-build", key).OptiBuild);

    [TestMethod]
    public void A_bad_opti_build_key_is_an_error_naming_the_keys() =>
        Assert.AreEqual("--opti-build takes one of: y4my4my4m, wilsjo2, wilsjo2-mfg, janblade, jlrouzies", Errors(Game, "--opti-build", "wilsjo3"));

    [TestMethod]
    [DataRow("sm86", OwnFrameGeneration.Sm86)]
    [DataRow("SM86-WINMM", OwnFrameGeneration.Sm86Winmm)]
    [DataRow("sm86-dxgi", OwnFrameGeneration.Sm86Dxgi)]
    [DataRow("sm86-d3d12", OwnFrameGeneration.Sm86D3d12)]
    [DataRow("sm86-dbghelp", OwnFrameGeneration.Sm86Dbghelp)]
    [DataRow("Enabler", OwnFrameGeneration.Enabler)]
    public void Own_fg_takes_a_stored_set_by_its_name_in_any_case(string name, OwnFrameGeneration set) =>
        Assert.AreEqual(set, Request(Game, "--own-fg", name).OwnFrameGeneration);

    [TestMethod]
    public void Own_fg_with_no_value_is_an_error() =>
        Assert.AreEqual("--own-fg takes the path of the .dll you downloaded, or a name you used before", Errors(Game, "--own-fg"));

    [TestMethod]
    public void Own_fg_with_a_path_says_importing_is_not_available_yet() =>
        Assert.StartsWith("--own-fg: taking a downloaded .dll by its path is not available yet", Errors(Game, "--own-fg", @"C:\Downloads\version.dll"));

    [TestMethod]
    [DataRow("--help")]
    [DataRow("-h")]
    public void Help_with_a_folder_is_help(string option) => Assert.IsInstanceOfType<CliHelp>(Parse(Game, option));

    [TestMethod]
    public void Version_alone_is_the_version() => Assert.IsInstanceOfType<CliVersion>(Parse("--version"));

    [TestMethod]
    public void No_arguments_are_no_arguments() => Assert.IsInstanceOfType<CliNoArguments>(Parse());

    [TestMethod]
    public void Options_without_a_folder_are_an_error() => Assert.AreEqual("the game's folder is missing", Errors("--check"));

    [TestMethod]
    [DataRow("--check")]
    [DataRow("--remove")]
    [DataRow("--dxvk")]
    [DataRow("--no-dxvk")]
    [DataRow("--remix-swap")]
    [DataRow("--vr")]
    [DataRow("--no-gpu-pref")]
    [DataRow("--feed-helper")]
    public void A_flag_takes_no_value(string flag) => Assert.Contains("false", Errors(Game, flag, "false"));

    [TestMethod]
    public void Version_takes_no_value() => _ = Errors("--version", "false");

    [TestMethod]
    public void A_folder_starting_with_at_is_a_folder_never_a_response_file() =>
        Assert.AreEqual(@"@Games\Game", Request(@"@Games\Game").Folder);

    [TestMethod]
    public void An_at_argument_beside_a_folder_is_a_second_folder_not_more_arguments() => Assert.Contains("@args.rsp", Errors(Game, "@args.rsp"));

    [TestMethod]
    [DataRow("--rotue")]
    [DataRow("-x")]
    public void A_lone_unknown_option_is_an_error_never_the_folder(string option)
    {
        Assert.Contains(option, Errors(option));
        Assert.Contains(option, Errors(option, Game));
    }
}
