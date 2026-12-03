using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Gpu;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Gpu;
using SecondLight.Core.Tests.Library.Stores;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>Windows as the service reads and changes it: the registries, the running programs, the card.</summary>
internal sealed class ServiceFakes
{
    private readonly ISignatureVerifier _signatures = new FakeSigner();
    private readonly IFreeSpace _space = new FakeFreeSpace(("", new DriveSpace("G:", 1L << 40)));
    private readonly ApiSearch _apiSearch = new([]);
    private readonly ILoggerFactory _loggers = NullLoggerFactory.Instance;

    public FakeUserRegistry User { get; } = new();

    public FakeRegistry Machine { get; } = new();

    public FakeProcesses Processes { get; } = new();

    /// <summary>Which folders the current user may write into.</summary>
    public FakeFolderAccess Access { get; } = new();

    // The access as the host takes it.
    private IFolderAccess WriteAccess => Access;

    // The fakes as the host takes them.
    private IUserRegistry UserSeam => User;

    private IRegistry MachineSeam => Machine;

    private IProcesses ProcessesSeam => Processes;

    private IGpuReader CardSeam => Card;

    /// <summary>The card Windows reports: an RTX 4070 alone.</summary>
    public FakeGpu Card { get; } = new(GpuReadings.Card("NVIDIA GeForce RTX 4070"));

    /// <summary>The card beside the processor's own graphics: a plan sets the game's graphics preference.</summary>
    public void TwoCards() =>
        Card.Reading = new([GpuReadings.Card("NVIDIA GeForce RTX 4070"), GpuReadings.Adapter(GpuReadings.Intel, "Intel(R) UHD Graphics 770")], null, []);

    /// <summary>
    /// The host over these fakes, the clock, the person's choices and the network given, the tool's data in
    /// <paramref name="data"/>, whose parent stands for the local app data folder, so the layer folder lies in it as the app's does.
    /// </summary>
    public ServiceHost Host(TimeProvider time, IGameChoices choices, Func<NetOptions, HttpMessageHandler> http, string data, string system)
    {
        return new()
        {
            Time = time,
            Net = new("1.0.0-test"),
            Http = http,
            Loggers = _loggers,
            Gpu = CardSeam,
            Processes = ProcessesSeam,
            Access = WriteAccess,
            Machine = MachineSeam,
            User = UserSeam,
            Folders = Folders(data),
            Signatures = _signatures,
            Space = _space,
            Choices = choices,
            ApiSearch = _apiSearch,
            DataFolder = data,
            Settings = Settings(data, time),
            GameStates = new(data, time),
            SystemFolder = system,
            ToolVersion = "1.0.0-test",
        };
    }

    // The known folders: the local app data folder is the data folder's parent.
    private static HostFolders Folders(string data) => new(null, Path.GetDirectoryName(data), null, null, null);

    // The process's one settings store, in the tool's data folder.
    private SettingsStore Settings(string data, TimeProvider time) => new(data, time, _loggers.CreateLogger<SettingsStore>());
}

/// <summary>The card and driver Windows reports, as the test sets them.</summary>
internal sealed class FakeGpu(params GraphicsAdapter[] adapters) : IGpuReader
{
    public GpuReading Reading { get; set; } = new(adapters, null, []);

    public GpuReading Read() => Reading;
}
