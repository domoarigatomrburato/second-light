using SecondLight.Core.Executables;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>
/// What an install of a route into one game is asked for, as the app states it once: the game, the route and its offer, the
/// facts and the settings, the other installs. The folders and the executable come from the game, the Remix runtime from the
/// facts; every phase's own request is built from it here, in one place.
/// </summary>
internal sealed record RouteInstallRequest
{
    /// <summary>The game, as the library read it.</summary>
    public required GameEntry Game { get; init; }

    /// <summary>The game's route dropdown, which <see cref="Route"/> must be on and usable.</summary>
    public required RouteChoice Offer { get; init; }

    /// <summary>The route chosen.</summary>
    public required RouteId Route { get; init; }

    /// <summary>
    /// The game and the card as the routes read them. Where the game keeps its own DLSS runtimes must be read with the
    /// folder's record: the runtime reader leaves out the files the record lists as ours.
    /// </summary>
    public required RouteFacts Facts { get; init; }

    /// <summary>The person's settings; only those the route shows for the game are read.</summary>
    public required RouteSettings Settings { get; init; }

    /// <summary>The install folders, full, of the person's other installs: where their ReShade settings are looked for.</summary>
    public IReadOnlyList<string> OtherInstallFolders { get; init; } = [];

    /// <summary>The build installing, as the record names it.</summary>
    public required string ToolVersion { get; init; }

    /// <summary>"Install anyway" on a card DLSS cannot run on: a one-off, never kept.</summary>
    public bool IgnoreGpuMismatch { get; init; }

    /// <summary>Whether the caller offers "install anyway" (the window does, the command line does not): a card refusal points to it only then.</summary>
    public bool OffersInstallAnyway { get; init; } = true;

    /// <summary>The tool's own copy of the person's frame generation files (<c>own-fg</c> in its data folder); null when it has none.</summary>
    public string? OwnFrameGenerationStore { get; init; }

    /// <summary>
    /// The settings as the route reads them for the game (<see cref="ShownSettings.Reset"/>): those it does not show back at their
    /// defaults. Every phase's request gets these in place of the raw settings.
    /// </summary>
    internal RouteSettings Read => ShownSettings.Reset(Route, Facts, Settings);

    /// <summary>The components the route installs, in catalog order: what the gather fetches and the plan asks.</summary>
    internal IReadOnlyList<string> Components => RouteComponents.Of(Route, Facts, Read);

    /// <summary>The game folder, full and without a trailing separator: the boundary of everything the install touches.</summary>
    internal string GameFolder => Game.FullFolder;

    /// <summary>The install folder, full, where the record is (<see cref="GameEntry.RecordFolder"/>).</summary>
    internal string InstallFolder => Game.RecordFolder;

    /// <summary>The game's executable, full. A game the library found none in is refused before anything asks for it.</summary>
    internal string Executable => Path.GetFullPath(Game.Executable ?? throw new InvalidOperationException($"{Game.Name} has no executable to install beside"));

    /// <summary>
    /// What the survey reads: the folders, the record found in the install folder, and Windows' own <paramref name="systemFolder"/>;
    /// the other installs only for the feeder, the one route that carries their ReShade settings over.
    /// </summary>
    internal SurveyRequest Survey(RecordedInstall? recorded, string systemFolder) => new(GameFolder, InstallFolder, recorded, systemFolder)
    {
        OtherInstallFolders = Route == RouteId.Feeder ? OtherInstallFolders : [],
        Executable = Executable,
        RemixRuntime = Facts.Runtimes.RemixRuntime,
    };

    /// <summary>
    /// What the route plan is built for. The record's game is the executable's name, the architecture and the API as the facts
    /// read them; an architecture not known is refused in phase 1, so its stand-in never reaches a record.
    /// </summary>
    internal PlanRequest Plan() => new(
        GameFolder,
        InstallFolder,
        new InstallPaths(GameFolder).Relative(Executable),
        Facts,
        Components,
        [Path.GetFileName(Executable)],
        new(Route, Read, Facts.Bitness ?? Bitness.Bits64, Facts.Api, Game.Source),
        ToolVersion);

    /// <summary>What the gather fetches for.</summary>
    internal GatherRequest Gather() => new(Route, Facts, Read, Components) { PlaceMismatch = IgnoreGpuMismatch, OwnFrameGenerationStore = OwnFrameGenerationStore };

    /// <summary>
    /// What the checks before the transaction read: <paramref name="plan"/> over the folder as <paramref name="survey"/> read
    /// it, with the Agility SDK request this Windows cannot meet when the executable makes one.
    /// </summary>
    internal RefusalRequest Refusal(InstallPlan plan, FolderSurvey survey, AgilityUnmet? agility) => new(Game, Offer, Facts, Read, plan, survey)
    {
        IgnoreGpuMismatch = IgnoreGpuMismatch,
        OffersInstallAnyway = OffersInstallAnyway,
        OwnFrameGenerationStore = OwnFrameGenerationStore,
        Agility = agility,
    };
}
