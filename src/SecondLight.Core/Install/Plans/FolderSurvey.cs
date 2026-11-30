using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What the survey reads, and where.</summary>
/// <param name="GameFolder">The game folder, full.</param>
/// <param name="InstallFolder">The install folder (the executable's), full.</param>
/// <param name="Recorded">The folder's record as <see cref="InstallRecords"/> found it; null when there is none.</param>
/// <param name="SystemFolder">Windows' <c>System32</c> folder, whose <c>d3dcompiler_47.dll</c> the game's is compared with.</param>
internal sealed record SurveyRequest(string GameFolder, string InstallFolder, RecordedInstall? Recorded, string SystemFolder)
{
    /// <summary>The install folders, full, of the person's other installs: where their ReShade settings are looked for, and nowhere else.</summary>
    public IReadOnlyList<string> OtherInstallFolders { get; init; } = [];

    /// <summary>
    /// The game's executable, full, whose imports name the loader the multi-frame generation unlock can go in as; null to read
    /// none. Required, so no caller leaves it out by mistake.
    /// </summary>
    public required string? Executable { get; init; }

    /// <summary>
    /// The RTX Remix <c>.trex</c> folder, full, as the game's runtimes found it; null when the game has none. Required, so no
    /// caller leaves it out by mistake: the remix plan refuses facts naming a runtime the survey did not read.
    /// </summary>
    public required string? RemixRuntime { get; init; }
}

/// <summary>
/// Everything the route plans read from the game folder (and the person's ReShade settings from their other installs), in one
/// pass, so that <see cref="RoutePlans"/> is a pure function: which of the names a plan may look at are there, whose they are
/// and what their rows ask of them, the config files' bytes, and Windows' compiler version. Reads only: writes nothing,
/// requests nothing. Every path is relative to the game folder, <c>/</c> separated. Where the game keeps its own DLSS runtimes
/// is in the route facts, not here.
/// </summary>
internal sealed record FolderSurvey
{
    /// <summary>The names looked at that are there, and what each is.</summary>
    public required IReadOnlyDictionary<string, SurveyedFile> Present { get; init; }

    /// <summary>The paths the previous install keeps moved aside (a backup behind the path), which a plan keeps aside by naming them again.</summary>
    public required IReadOnlySet<string> MovedAside { get; init; }

    /// <summary>Every path the previous install's record lists.</summary>
    public required IReadOnlySet<string> Previous { get; init; }

    /// <summary>Each component's id and version as the previous install's record lists them; empty on a fresh install.</summary>
    public required IReadOnlyDictionary<string, string> PreviousComponents { get; init; }

    /// <summary>The settings the previous install read; null on a fresh install.</summary>
    public required RouteSettings? PreviousChoices { get; init; }

    /// <summary>The install folder, relative to the game folder: empty when they are one.</summary>
    public required string InstallFolder { get; init; }

    /// <summary>
    /// The preset the <c>ReShade.ini</c> beside the executable names, when it lies below the install folder; null otherwise.
    /// Its bytes are among <see cref="Contents"/> when it is there.
    /// </summary>
    public string? NamedPreset { get; init; }

    /// <summary>The bytes of each config file that is there, by path.</summary>
    public required IReadOnlyDictionary<string, ReadOnlyMemory<byte>> Contents { get; init; }

    /// <summary>The file version of Windows' own <c>d3dcompiler_47.dll</c>; null when it cannot be read.</summary>
    public required string? SystemCompilerVersion { get; init; }

    /// <summary>
    /// The newest <c>ReShade.ini</c> among the person's other installs that holds keys of <see cref="ReShadeIni.CarriedSections"/>;
    /// null when none does.
    /// </summary>
    public OtherReShadeIni? OtherReShade { get; init; }

    /// <summary>What the multi-frame generation unlock's loader finds: the names the executable imports, and a loader's plugins.</summary>
    public LoaderFacts Loader { get; init; } = LoaderFacts.None;

    /// <summary>The RTX Remix <c>.trex</c> folder, relative to the game folder; null when the game has none.</summary>
    public string? RemixFolder { get; init; }

    /// <summary>The path of <paramref name="name"/> beside the executable; a relative path below it when it holds <c>/</c>.</summary>
    public string Beside(string name) => Join(InstallFolder, name);

    /// <summary>Whether a plan moves <paramref name="path"/> aside: a file there that is not ours, or one the previous install keeps aside.</summary>
    public bool KeptAside(string path) => At(path) is { Ours: false } || (At(path) is null && MovedAside.Contains(path));

    /// <summary>What is at <paramref name="path"/>; null when nothing the survey looked at is there.</summary>
    public SurveyedFile? At(string path) => Present.GetValueOrDefault(path);

    /// <summary>Whether a file that is not ours is at <paramref name="path"/> now: one the plan moves aside, unlike one an earlier install already did.</summary>
    public bool Foreign(string path) => At(path) is { Ours: false };

    /// <summary>Whether the survey read an OptiScaler under <paramref name="name"/> beside the executable: by the name its version resource gives.</summary>
    public bool HoldsOptiScaler(string name) => At(Beside(name)) is { IsOptiScaler: true };

    /// <summary>The bytes of the config file at <paramref name="path"/>; null when there is none.</summary>
    public ReadOnlyMemory<byte>? Content(string path) => Contents.TryGetValue(path, out ReadOnlyMemory<byte> bytes) ? bytes : default(ReadOnlyMemory<byte>?);

    /// <summary>Reads the folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    /// <exception cref="IOException">A file the survey must read could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A file the survey must read could not be opened.</exception>
    public static async Task<FolderSurvey> ReadAsync(SurveyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        InstallPaths paths = new(request.GameFolder);
        var prior = PriorInstall.Of(request.Recorded, paths, NullLogger.Instance);
        string install = paths.Relative(Path.GetFullPath(request.InstallFolder));
        string? remix = RemixBelow(request, paths);
        Dictionary<string, SurveyedFile> present = await PresentAsync(paths, prior, install, remix, cancellationToken);
        Dictionary<string, ReadOnlyMemory<byte>> contents = await ContentsAsync(paths, install, cancellationToken);
        string? preset = await NamedPresetAsync(paths, install, contents, cancellationToken);
        string? systemCompiler = await SurveyedFile.VersionAsync(Path.Join(request.SystemFolder, KnownFiles.Compiler), cancellationToken);
        return await BesideAsync(
            new()
            {
                RemixFolder = remix,
                Present = present,
                MovedAside = Keys(prior, movedAsideOnly: true),
                Previous = Keys(prior, movedAsideOnly: false),
                PreviousComponents = prior.Components,
                PreviousChoices = prior.Choices,
                InstallFolder = install,
                NamedPreset = preset,
                Contents = contents,
                SystemCompilerVersion = systemCompiler,
            },
            request,
            prior,
            cancellationToken);
    }

    // survey with what lies beside the folder's own files: the person's other ReShade settings, and the executable's loader facts.
    private static async Task<FolderSurvey> BesideAsync(FolderSurvey survey, SurveyRequest request, PriorInstall prior, CancellationToken cancellationToken) => survey with
    {
        OtherReShade = await OtherReShadeIni.NewestAsync(request.InstallFolder, request.OtherInstallFolders, cancellationToken),
        Loader = await LoaderFacts.ReadAsync(request.Executable, prior, cancellationToken),
    };

    // The .trex folder the request names, relative to the game folder; null when the game has none.
    private static string? RemixBelow(SurveyRequest request, InstallPaths paths) =>
        request.RemixRuntime is { } trex ? RecordPaths.KeyBelow(paths.GameFolder, trex) : null;

    // Every path looked at that is there: whether it is ours, and what its row reads of it.
    private static async Task<Dictionary<string, SurveyedFile>> PresentAsync(InstallPaths paths, PriorInstall prior, string install, string? remix, CancellationToken cancellationToken)
    {
        Dictionary<string, SurveyedFile> present = [with(StringComparer.OrdinalIgnoreCase)];
        foreach ((string relative, SurveyReads reads) in SurveyedNames.Below(install, remix))
        {
            string full = paths.Full(relative);
            if (File.Exists(full))
            {
                present[relative] = await SurveyedFile.ReadAsync(prior, full, reads, cancellationToken);
            }
        }

        return present;
    }

    // The config files that are there, read whole.
    private static async Task<Dictionary<string, ReadOnlyMemory<byte>>> ContentsAsync(InstallPaths paths, string install, CancellationToken cancellationToken)
    {
        Dictionary<string, ReadOnlyMemory<byte>> contents = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (string relative in SurveyedNames.Configs.Select(name => Join(install, name)))
        {
            if (File.Exists(paths.Full(relative)))
            {
                contents[relative] = await File.ReadAllBytesAsync(paths.Full(relative), cancellationToken);
            }
        }

        return contents;
    }

    // The preset ReShade.ini names below the install folder, read into contents when it is there: the one file a plan edits
    // under a name the person chose.
    private static async Task<string?> NamedPresetAsync(InstallPaths paths, string install, Dictionary<string, ReadOnlyMemory<byte>> contents, CancellationToken cancellationToken)
    {
        string? named = contents.TryGetValue(Join(install, PlanNames.ReShadeIni), out ReadOnlyMemory<byte> ini) ? ReShadeIni.NamedPreset(ini) : null;
        if (ReShadeIni.PresetBelow(named, install.Length == 0 ? paths.GameFolder : paths.Full(install)) is not { } below)
        {
            return null;
        }

        string preset = Join(install, below);
        if (File.Exists(paths.Full(preset)))
        {
            contents[preset] = await File.ReadAllBytesAsync(paths.Full(preset), cancellationToken);
        }

        return preset;
    }

    /// <summary><paramref name="name"/> in <paramref name="folder"/>, both relative to the game folder; the name alone for the game folder itself.</summary>
    internal static string Join(string folder, string name) => folder.Length == 0 ? name : folder + "/" + name;

    // The paths the previous install's record lists, or only those it keeps moved aside.
    private static HashSet<string> Keys(PriorInstall prior, bool movedAsideOnly) =>
    [
        with(StringComparer.OrdinalIgnoreCase),
        .. prior.Entries.Select(entry => entry.Value.Entry).Where(entry => !movedAsideOnly || entry.State == EntryState.MovedAside).Select(entry => RecordPaths.Key(entry.Path)),
    ];
}

/// <summary>The names <see cref="FolderSurvey"/> looks at beside the executable, and the config files whose bytes it reads.</summary>
internal static class SurveyedNames
{
    /// <summary>
    /// The one list of the files a plan may look at: each a path below the executable's folder, and what is read of it. A
    /// route that needs another file's facts adds its row here; a name not listed is never read. A name listed twice is read
    /// once, for everything its rows ask.
    /// </summary>
    public static readonly (string Name, SurveyReads Reads)[] Looked = Merged(
    [
        .. PlanNames.ReShadeProxies.Select(name => (name, SurveyReads.Proxy)),
        .. PlanNames.AllAddOns.Concat(PlanNames.OptiScalerCompanions).Select(name => (name, SurveyReads.None)),
        (KnownFiles.Compiler, SurveyReads.Version),
        .. SourceEngine.Folders.Select(folder => (SourceEngine.RendererIn(folder), SurveyReads.Architecture)),

        // optiscaler: the names it may load as, each told apart as OptiScaler or not (the own frame generation files' DLL
        // names are among them); the own files' other names, and what its releases before 0.9 left. uplift: a
        // nvngx_dlssnr.dll beside the executable.
        .. PlanNames.OptiScalerProxies.Select(name => (name, SurveyReads.Proxy)),
        .. PlanNames.OwnFrameGenerationNames.Concat(PlanNames.OptiScalerLeftovers).Select(name => (name, SurveyReads.None)),
        (KnownFiles.NeuralRendering, SurveyReads.None),

        // RTX 40 multi-frame generation: the names its loader can take, and the loader's settings beside each.
        .. MultiFrameGeneration.LoaderNames.SelectMany(name => new[] { name, MultiFrameGeneration.IniOf(name) }).Select(name => (name, SurveyReads.None)),
    ]);

    /// <summary>The config files beside the executable whose bytes a plan edits.</summary>
    public static readonly string[] Configs = [PlanNames.ReShadeIni, PlanNames.BridgeConfig, PlanNames.ReShadePreset, PlanNames.FeederConfig, PlanNames.HelperReShadeIni, KnownFiles.OptiScalerIni];

    /// <summary>
    /// Every path looked at, relative to the game folder: <see cref="Looked"/> below <paramref name="install"/>, and Remix's
    /// rows below its <c>.trex</c> at <paramref name="remix"/> (null: none); a path listed twice read once, for everything its
    /// rows ask.
    /// </summary>
    public static (string Name, SurveyReads Reads)[] Below(string install, string? remix) =>
        Merged([.. Looked.Select(row => (FolderSurvey.Join(install, row.Name), row.Reads)), .. RemixRoute.SurveyRows(remix)]);

    private static (string Name, SurveyReads Reads)[] Merged(IEnumerable<(string Name, SurveyReads Reads)> rows) =>
        [.. rows.GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase).Select(name => (name.Key, name.Aggregate(SurveyReads.None, (reads, row) => reads | row.Reads)))];
}
