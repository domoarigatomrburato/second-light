#if WINDOWS
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Gpu;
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
    public static CliHost? Host()
    {
        WindowsRegistry machine = new();
        ServiceHost host = Service(
            Http(),
            new WindowsGpuReader(machine),
            new WindowsProcesses(),
            new WindowsFolderAccess(),
            machine,
            new WindowsUserRegistry(),
            new AuthenticodeVerifier(),
            new DriveFreeSpace(),
            WindowsKnownFolders.Read());
        return Of(host);
    }

    // The run's host over host: its data folder, and a service told where to report a wait.
    private static CliHost Of(ServiceHost host) => new(host.DataFolder, waiting => new GameService(host) { Waiting = waiting });

    // The service's seams: Windows' own as given, and the tool's data folder and Unreal Engine 3's settings below the machine's known folders.
    private static ServiceHost Service(
        HttpMessageHandler http,
        IGpuReader gpu,
        IProcesses processes,
        IFolderAccess access,
        IRegistry machine,
        IUserRegistry user,
        ISignatureVerifier signatures,
        IFreeSpace space,
        HostFolders folders) => new()
        {
            Time = TimeProvider.System,
            Http = http,
            Loggers = NullLoggerFactory.Instance,
            Gpu = gpu,
            Processes = processes,
            Access = access,
            Machine = machine,
            User = user,
            Folders = folders,
            Signatures = signatures,
            Space = space,
            Choices = new NoChoices(),
            ApiSearch = new(Documents(folders)),
            DataFolder = DataFolder(folders),
            SystemFolder = Environment.SystemDirectory,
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
