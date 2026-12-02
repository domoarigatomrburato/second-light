#if WINDOWS
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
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
    public static CliHost? Host() => Host(new CliSeams(
        Http,
        new WindowsGpuReader(new WindowsRegistry()),
        new AuthenticodeVerifier(),
        new WindowsUserRegistry(),
        TimeProvider.System,
        new NoChoices(),
        WindowsKnownFolders.Read(),
        Environment.SystemDirectory,
        Shared));

    /// <summary>
    /// The run's host over <paramref name="seams"/> and Windows' own running programs, folder access, machine registry and free
    /// space: the tool's data folder below the local app data folder, Unreal Engine 3's settings below Documents.
    /// </summary>
    internal static CliHost Host(CliSeams seams)
    {
        ServiceHost host = Service(seams, new WindowsProcesses(), new WindowsFolderAccess(), new WindowsRegistry(), new DriveFreeSpace());
        return new(host.DataFolder, waiting => seams.Service(host, waiting));
    }

    // The service the process runs, holding the job lock every copy of the tool shares.
    private static GameService Shared(ServiceHost host, IProgress<JobWaiting> waiting) => new(host) { Waiting = waiting };

    // The service's seams: Windows' own as given, the rest as the caller gives them, and the tool's data folder and Unreal
    // Engine 3's settings below the known folders.
    private static ServiceHost Service(CliSeams seams, IProcesses processes, IFolderAccess access, IRegistry machine, IFreeSpace space) => new()
    {
        Time = seams.Time,
        Http = seams.Http(),
        Loggers = NullLoggerFactory.Instance,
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
        DataFolder = DataFolder(seams.Folders),
        SystemFolder = seams.SystemFolder,
        ToolVersion = CliRunner.Version,
    };

    // The one transport every request goes through.
    private static SocketsHttpHandler Http() => NetHandler.Create(new NetOptions(CliRunner.Version));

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
