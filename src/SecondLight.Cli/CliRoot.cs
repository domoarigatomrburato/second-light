#if WINDOWS
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Storage;
using SecondLight.Windows.Gpu;
using SecondLight.Windows.Platform;
using SecondLight.Windows.Signatures;
#endif

namespace SecondLight.Cli;

/// <summary>The command line's composition root: the Windows seams on Windows, nothing on any other host.</summary>
internal static class CliRoot
{
#if WINDOWS
    /// <summary>The process's data folder and service over Windows' own seams.</summary>
    public static CliHost? Host() => Of(Service(WindowsSeams()));

    /// <summary>The service's seams over <paramref name="seams"/>, with the parts <see cref="CliSeams"/> says the root always builds.</summary>
    internal static ServiceHost Service(CliSeams seams) =>
        Service(seams, new(CliRunner.Version), NullLoggerFactory.Instance, new WindowsProcesses(), new WindowsFolderAccess(), new WindowsRegistry(), new DriveFreeSpace());

    // The run's host over host: its data folder, and the service the process runs, holding the job lock every copy of the tool shares.
    private static CliHost Of(ServiceHost host) => new(host.DataFolder, waiting => new GameService(host) { Waiting = waiting });

    // The service's seams: the network's limits and Windows' own as given, the rest as the caller gives them, the tool's data
    // folder, Unreal Engine 3's settings below the known folders, and the process's one settings store and per-game state in
    // that data folder.
    private static ServiceHost Service(CliSeams seams, NetOptions net, ILoggerFactory loggers, IProcesses processes, IFolderAccess access, IRegistry machine, IFreeSpace space)
    {
        string dataFolder = DataFolder(seams.Folders);
        return new()
        {
            Time = seams.Time,
            Net = net,
            Http = seams.Http,
            Loggers = loggers,
            Gpu = seams.Gpu,
            Processes = processes,
            Access = access,
            Machine = machine,
            User = seams.User,
            Folders = seams.Folders,
            Signatures = seams.Signatures,
            Space = space,
            Choices = seams.Choices,
            ApiSearch = new(Documents(seams.Folders)),
            DataFolder = dataFolder,
            Settings = Settings(dataFolder, seams.Time),
            GameStates = new(dataFolder, seams.Time),
            SystemFolder = seams.SystemFolder,
            ToolVersion = net.Version,
        };
    }

    // The process's own seams: Windows' and the network's, with one System32 folder for the card's driver and the service.
    private static CliSeams WindowsSeams()
    {
        string systemFolder = Environment.SystemDirectory;
        return new(
            CliRunner.Http,
            new WindowsGpuReader(new WindowsRegistry(), systemFolder),
            new AuthenticodeVerifier(),
            new WindowsUserRegistry(),
            TimeProvider.System,
            new NoChoices(),
            WindowsKnownFolders.Read(),
            systemFolder);
    }

    // The person's settings, in the tool's data folder: one store for the process.
    private static SettingsStore Settings(string dataFolder, TimeProvider time) => new(dataFolder, time, NullLogger<SettingsStore>.Instance);

    // Where Unreal Engine 3 keeps a player's settings: the Documents known folder.
    private static string[] Documents(HostFolders folders) => folders.Documents is { } documents ? [documents] : [];

    // Every Windows profile has a local app data folder.
    private static string DataFolder(HostFolders folders) => folders.DataFolder ?? throw new InvalidOperationException("Windows names no local app data folder");

    // The person's choices per game folder, empty until the settings (M7) keep them.
    private sealed class NoChoices : IGameChoices
    {
        public GameChoices? ForFolder(string gameFolder) => null;
    }
#else
    /// <summary>Nothing: the command line runs on Windows only.</summary>
    public static CliHost? Host() => null;
#endif
}
