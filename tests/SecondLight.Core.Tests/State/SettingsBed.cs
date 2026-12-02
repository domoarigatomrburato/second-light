using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.State;

/// <summary>A settings store on a throwaway data folder, two game folders, a clock whose waits are instant, and a drive that can fill up.</summary>
internal sealed class SettingsBed : IDisposable
{
    /// <summary>The settings' mutex, the same in every process.</summary>
    public const string MutexName = @"Local\second-light-settings";

    private readonly GameTree _data = new("second-light");
    private readonly GameTree _games = new GameTree("Games").Folder("Alpha").Folder("Bravo");

    public SettingsBed() => Store = NewStore();

    /// <summary>The tool's data folder.</summary>
    public string Root => _data.Root;

    public RecordingTimers Time { get; } = new();

    public FakeLogger Logger { get; } = new();

    public SettingsStore Store { get; }

    /// <summary>The settings file.</summary>
    public string File => Path.Join(Root, SettingsStore.FileName);

    /// <summary>A game folder of the bed, by name, as spelled.</summary>
    public string Folder(string name) => _games.PathOf(name);

    /// <summary>The game in the bed's folder <paramref name="name"/>.</summary>
    public GameIdentity Game(string name) => GameIdentity.Of(Folder(name));

    /// <summary>While set, every write finds the drive full.</summary>
    public bool DriveFull { get; set; }

    /// <summary>While set, opening the mutex is refused, as an elevated CLI's mutex refuses the app.</summary>
    public bool MutexRefused { get; set; }

    /// <summary>Another store on the same data folder, as another process has.</summary>
    public SettingsStore NewStore() => new(
        Root,
        Time,
        Logger,
        file => new FullDriveStream(file, () => DriveFull, FullDriveStream.HostError),
        name => MutexRefused ? throw new UnauthorizedAccessException($"Access to the mutex {name} is denied.") : NamedMutex.Open(name));

    public void Plant(string json) => TestFiles.Plant(File, json);

    /// <summary>The file holding <paramref name="document"/>, as a person or another build wrote it.</summary>
    public void Plant(JsonObject document) => Plant(document.ToJsonString());

    /// <summary>The file holding only <c>dlss_hold</c>, with <paramref name="entries"/>.</summary>
    public void PlantHold(params JsonNode?[] entries) => Plant(new JsonObject { ["dlss_hold"] = new JsonArray(entries) });

    public JsonObject OnDisk() => (JsonObject)JsonNode.Parse(System.IO.File.ReadAllText(File))!;

    /// <summary><paramref name="folder"/> as a JSON string.</summary>
    public static string Quoted(string folder) => JsonValue.Create(folder).ToJsonString();

    /// <summary>What the store logged, oldest first.</summary>
    public string[] Logged() => [.. Logger.Collector.GetSnapshot().Select(record => record.Message)];

    /// <summary>The file's <c>dlss_hold</c>, as JSON.</summary>
    public string HoldOnDisk() => OnDisk()["dlss_hold"]!.ToJsonString();

    /// <summary>The folders held, as read now.</summary>
    public string[] Held() => [.. Store.DlssHold().Select(game => game.Folder)];

    /// <summary>Holds the games named, through the bed's store.</summary>
    public void Hold(CancellationToken cancellationToken, params string[] names)
    {
        foreach (string name in names)
        {
            Store.SetDlssHold(Game(name), held: true, cancellationToken);
        }
    }

    public StoreNoticeKind[] Notices() => [.. Store.TakeNotices().Select(notice => notice.Kind)];

    /// <summary>The one notice queued since the last call.</summary>
    public StoreNotice Notice() => Store.TakeNotices().Single();

    public void Dispose()
    {
        _data.Dispose();
        _games.Dispose();
    }
}
