using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.State;

/// <summary>A per-game state store on a throwaway data folder, with one game, a clock whose waits are instant, and a drive that can fill up.</summary>
internal sealed class StateBed : IDisposable
{
    private readonly GameTree _data = new("second-light");
    private readonly GameTree _game = new("Some Game");

    public StateBed()
    {
        Game = GameIdentity.Of(_game.Root);
        Store = NewStore();
    }

    /// <summary>The tool's data folder.</summary>
    public string Root => _data.Root;

    public RecordingTimers Time { get; } = new();

    public GameIdentity Game { get; }

    public GameStateStore Store { get; }

    /// <summary>The game's file, <c>games\&lt;key&gt;.json</c>.</summary>
    public string File => Path.Join(Root, "games", Game.Key + ".json");

    /// <summary>The game's mutex, the same in every process.</summary>
    public string MutexName => StoreFile.MutexNameOf(File);

    /// <summary>The drive, the mutexes and the points to act at, shared by every store of the bed.</summary>
    public StoreSeams Seams { get; } = new();

    /// <summary>Another store on the same data folder, as another process (or a second instance) has.</summary>
    public GameStateStore NewStore() => new(Root, Time, Seams.Through, Seams.Open);

    public void Plant(string json) => TestFiles.Plant(File, json);

    public JsonObject OnDisk() => (JsonObject)JsonNode.Parse(System.IO.File.ReadAllText(File))!;

    public void Set(string key, int value, CancellationToken cancellation) => Store.Update(Game, state => state.Set(key, value, StateJson.Default.Int32), cancellation);

    public int Get(string key) => Store.Read(Game).Get(key, StateJson.Default.Int32);

    public StoreNoticeKind[] Notices() => [.. Store.TakeNotices().Select(notice => notice.Kind)];

    public void Dispose()
    {
        _data.Dispose();
        _game.Dispose();
    }
}

[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class StateJson : JsonSerializerContext;
