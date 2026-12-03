using System.CommandLine;
using System.CommandLine.Help;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Routes;

namespace SecondLight.Cli;

/// <summary>What the person asked of a game folder.</summary>
internal enum CliAction
{
    /// <summary>Install the route.</summary>
    Install,

    /// <summary>Read and report, writing nothing.</summary>
    Check,

    /// <summary>Uninstall from the record.</summary>
    Remove,

    /// <summary>Update the game's DLSS runtimes to NVIDIA's newest.</summary>
    DlssUpdate,

    /// <summary>Put the game's own DLSS runtimes back.</summary>
    DlssRestore,
}

/// <summary>The options of a run on a game folder, as given: nothing is checked against the game yet.</summary>
internal sealed record CliRequest
{
    public required string Folder { get; init; }

    public required CliAction Action { get; init; }

    /// <summary>The route asked for; null for the recommendation.</summary>
    public RouteId? Route { get; init; }

    /// <summary>DXVK on (true), off (false) or automatic (null).</summary>
    public bool? Dxvk { get; init; }

    public bool RemixSwap { get; init; }

    public bool Vr { get; init; }

    public bool NoGpuPreference { get; init; }

    public OptiScalerBuildKey? OptiBuild { get; init; }

    public bool FeedHelper { get; init; }

    /// <summary>The stored frame generation set named by <c>--own-fg</c>; null when not given.</summary>
    public OwnFrameGeneration? OwnFrameGeneration { get; init; }

    /// <summary>The runtime families <c>--family</c> names; empty for every family.</summary>
    public IReadOnlyList<RuntimeFamily> Families { get; init; } = [];

    /// <summary>Whether <c>--anticheat-anyway</c> was given.</summary>
    public bool AntiCheatAnyway { get; init; }

    /// <summary>Whether <c>--kept-anyway</c> was given.</summary>
    public bool KeptAnyway { get; init; }
}

/// <summary>The parse of the arguments: a usage error, a question about the tool, or a request on a game folder.</summary>
internal abstract record CliParse
{
    private protected CliParse()
    {
    }
}

/// <summary>The arguments do not parse: every error, as printed after <c>error: </c>.</summary>
internal sealed record CliUsageError(IReadOnlyList<string> Errors) : CliParse;

/// <summary><c>--help</c> or <c>-h</c>.</summary>
internal sealed record CliHelp : CliParse;

/// <summary><c>--version</c>.</summary>
internal sealed record CliVersion : CliParse;

/// <summary>No arguments at all.</summary>
internal sealed record CliNoArguments : CliParse;

/// <summary>A request on a game folder.</summary>
internal sealed record CliRun(CliRequest Request) : CliParse;

/// <summary>The command line's grammar (cli.md), parsed by System.CommandLine: one value per option, mutually exclusive options refused, an unknown option an error.</summary>
internal sealed class CliArguments
{
    private readonly RootCommand _root;
    private readonly Argument<string?> _folder = new("folder") { Arity = ArgumentArity.ZeroOrOne, Description = "the game's folder" };
    private readonly Option<bool> _check = new("--check") { Arity = ArgumentArity.Zero, Description = "read the game and report, writing nothing" };
    private readonly Option<bool> _remove = new("--remove") { Arity = ArgumentArity.Zero, Description = "uninstall, from the install record alone" };
    private readonly Option<RouteId?> _route = new("--route") { Description = "the route to install instead of the recommendation: " + string.Join(", ", CliValues.Routes), HelpName = "name", CustomParser = CliValues.Route };
    private readonly Option<bool> _dxvk = new("--dxvk") { Arity = ArgumentArity.Zero, Description = "run a DirectX game on Vulkan through DXVK" };
    private readonly Option<bool> _noDxvk = new("--no-dxvk") { Arity = ArgumentArity.Zero, Description = "turn the automatic DXVK choice off" };
    private readonly Option<bool> _remixSwap = new("--remix-swap") { Arity = ArgumentArity.Zero, Description = "replace a Remix runtime that has no neural pass with the community build (experimental)" };
    private readonly Option<bool> _vr = new("--vr") { Arity = ArgumentArity.Zero, Description = "also register ReShade's OpenXR layer (unverified with a headset)" };
    private readonly Option<bool> _noGpuPreference = new("--no-gpu-pref") { Arity = ArgumentArity.Zero, Description = "leave Windows' graphics setting alone" };
    private readonly Option<OptiScalerBuildKey?> _optiBuild = new("--opti-build") { Description = "another OptiScaler build: " + string.Join(", ", CliValues.OptiBuildKeys), HelpName = "key", CustomParser = CliValues.OptiBuild };
    private readonly Option<bool> _feedHelper = new("--feed-helper") { Arity = ArgumentArity.Zero, Description = "run DLSS in the feeder's 64-bit helper process" };
    private readonly Option<OwnFrameGeneration?> _ownFrameGeneration = new("--own-fg") { Description = "frame-generation files you downloaded, by a stored set's name: " + string.Join(", ", CliValues.OwnSets), Arity = ArgumentArity.ZeroOrOne, HelpName = "name", CustomParser = CliValues.OwnSet };
    private readonly DlssArguments _dlss = new();
    private readonly Option[] _installOnly;
    private readonly Option<bool> _version = new("--version") { Arity = ArgumentArity.Zero, Description = "the tool's version" };

    public CliArguments()
    {
        _ = _route.AcceptOnlyFromAmong([.. CliValues.Routes]);
        _installOnly = [_route, _dxvk, _noDxvk, _remixSwap, _vr, _noGpuPreference, _optiBuild, _feedHelper, _ownFrameGeneration];
        _root =
        [
            with("Second Light for NVIDIA RTX: installs, checks or removes DLSS 5 neural rendering in one game folder."),
            _folder, _check, _remove, .. _installOnly,
            _dlss.Update, _dlss.Restore, _dlss.Family, .. _dlss.Anyway,
            _version,
        ];

        // The usage text is the parser's own help; --version is the tool's own, answered alone as --help is.
        _ = _root.Options.Remove(_root.Options.OfType<VersionOption>().Single());

        AddRules();
    }

    // The folder never an option, and the usage errors of options that exclude each other or do not apply together.
    private void AddRules()
    {
        _folder.Validators.Add(CliValues.NotAnOption);
        CliRules.Exclusive(_root, _dxvk, _noDxvk);
        _dlss.AddRules(_root, [_check, _remove], _installOnly);
    }

    /// <summary>The usage text, as <c>--help</c> prints it.</summary>
    public string Usage() => CliRules.Usage(_root);

    /// <summary>The arguments parsed.</summary>
    public CliParse Parse(IReadOnlyList<string> arguments)
    {
        if (arguments.Count == 0)
        {
            return new CliNoArguments();
        }

        // Response files off: a folder may start with @.
        ParseResult result = _root.Parse(arguments, new ParserConfiguration { ResponseFileTokenReplacer = null });
        if (result.Errors.Count > 0)
        {
            return new CliUsageError([.. result.Errors.Select(error => error.Message)]);
        }

        if (result.Action is HelpAction)
        {
            return new CliHelp();
        }

        if (result.GetValue(_version))
        {
            return result.Tokens.Count == 1 ? new CliVersion() : new CliUsageError(["--version takes no other argument"]);
        }

        return result.GetValue(_folder) is { } folder ? new CliRun(Request(result, folder)) : new CliUsageError(["the game's folder is missing"]);
    }

    private CliRequest Request(ParseResult result, string folder) => new()
    {
        Folder = folder,
        Action = ActionOf(result),
        Route = result.GetValue(_route),
        Dxvk = result.GetValue(_dxvk) ? true : result.GetValue(_noDxvk) ? false : null,
        RemixSwap = result.GetValue(_remixSwap),
        Vr = result.GetValue(_vr),
        NoGpuPreference = result.GetValue(_noGpuPreference),
        OptiBuild = result.GetValue(_optiBuild),
        FeedHelper = result.GetValue(_feedHelper),
        OwnFrameGeneration = result.GetValue(_ownFrameGeneration),
        Families = _dlss.Families(result),
        AntiCheatAnyway = DlssArguments.Allows(result, DlssRefusalKind.AntiCheat),
        KeptAnyway = DlssArguments.Allows(result, DlssRefusalKind.Kept),
    };

    private CliAction ActionOf(ParseResult result) =>
        result.GetValue(_check) ? CliAction.Check
        : result.GetValue(_remove) ? CliAction.Remove
        : _dlss.ActionOf(result) ?? CliAction.Install;
}
