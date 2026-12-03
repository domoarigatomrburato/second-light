using Microsoft.Extensions.Logging;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Games;

/// <summary>
/// The process's seams a <see cref="GameService"/> is built from, as the composition root states them once: the clock, the
/// network, the logs, what Windows reports, the person's choices and the tool's folders.
/// </summary>
public sealed record ServiceHost
{
    /// <summary>The clock of every wait, age and note.</summary>
    public required TimeProvider Time { get; init; }

    /// <summary>The network's limits: the handler's connect timeout and the network client's own, from one instance.</summary>
    public required NetOptions Net { get; init; }

    /// <summary>
    /// Makes the handler every request goes through, from <see cref="Net"/>; the service's network client owns it and
    /// disposes it.
    /// </summary>
    public required Func<NetOptions, HttpMessageHandler> Http { get; init; }

    public required ILoggerFactory Loggers { get; init; }

    /// <summary>The graphics adapters and the driver, read once per service.</summary>
    public required IGpuReader Gpu { get; init; }

    /// <summary>The running programs: nothing is written into a game's folder while it runs.</summary>
    public required IProcesses Processes { get; init; }

    public required IFolderAccess Access { get; init; }

    /// <summary>The machine's registry, read only (a layer another program registered for all users).</summary>
    public required IRegistry Machine { get; init; }

    /// <summary>The current user's registry: layer registrations and graphics preferences.</summary>
    public required IUserRegistry User { get; init; }

    /// <summary>The machine's well-known folders: the layer folder lies below the local app data folder.</summary>
    public required HostFolders Folders { get; init; }

    public required ISignatureVerifier Signatures { get; init; }

    public required IFreeSpace Space { get; init; }

    /// <summary>The person's choices per game folder: the executable, the API and the architecture set by hand.</summary>
    public required IGameChoices Choices { get; init; }

    /// <summary>The person's settings, one store per process: the games marked "keep its own".</summary>
    public required SettingsStore Settings { get; init; }

    /// <summary>
    /// What the tool learned about each game, one store per process in the same data folder as <see cref="Settings"/>: the
    /// failure notes, and the folders the tool installed to.
    /// </summary>
    public required GameStateStore GameStates { get; init; }

    /// <summary>Where the graphics API decision may look beyond a game's folder.</summary>
    public required ApiSearch ApiSearch { get; init; }

    /// <summary>
    /// The tool's data folder, <c>%LOCALAPPDATA%\second-light</c>, full: the per-game state, the download cache
    /// (<c>cache</c>), the person's own frame generation files (<c>own-fg</c>) and the job lock's note live below it.
    /// </summary>
    public required string DataFolder { get; init; }

    /// <summary>Windows' <c>System32</c> folder, full.</summary>
    public required string SystemFolder { get; init; }

    /// <summary>The build running, as records, notes and the user agent name it.</summary>
    public required string ToolVersion { get; init; }
}
