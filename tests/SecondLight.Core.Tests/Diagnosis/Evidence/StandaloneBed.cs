using Microsoft.Extensions.Time.Testing;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.Library.Scanning;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>This folder, another one, the tool's data folder with the state store, and the standalone log in local app data written at a time.</summary>
internal sealed class StandaloneBed : IDisposable
{
    private readonly GameTree _local;

    public StandaloneBed(DateTimeOffset written)
    {
        _local = GameTree.Of(new TreeFile("RHI/Logs/standalone-dlssnr.log")
        {
            Content = "10:00:00.000 dlssnr attached; requested profile=sRGB\n10:00:01.000 on-present frame 5: NR=Success\n"u8.ToArray(),
            Modified = written,
        });
        Store = new GameStateStore(Path.Join(_local.Root, "second-light"), new FakeTimeProvider());
        Known(Here.Root, RouteId.Standalone);
    }

    public GameTree Here { get; } = new("Here");

    public GameTree OtherTree { get; } = new("Other");

    public string Other => OtherTree.Root;

    public GameStateStore Store { get; }

    /// <summary>The store's folder of per-game state files.</summary>
    public string StoreGames => Path.Join(_local.Root, "second-light", "games");

    public FakeInstallRecords Records { get; } = new();

    /// <summary>A folder the store knows, as the store spells it, with a record of <paramref name="route"/>, or an unreadable one when null.</summary>
    public void Known(string folder, RouteId? route)
    {
        var game = GameIdentity.Of(folder);
        FailureNotes.Keep(Store, game, FolderBed.Note, CancellationToken.None);
        Records.Add(game.Folder, route is { } id
            ? new RecordedInstall(InstallState.Installed, ["Game.exe"]) { Record = Recorded.Replay(id).Onto(Recorded.Install()) }
            : new RecordedInstall(InstallState.Unreadable, []));
    }

    /// <summary>The log as the reader reads it for this folder, the records asked through <paramref name="records"/> (<see cref="Records"/> when null).</summary>
    public Task<EvidenceReading<StandaloneReading>> ReadAsync(DateTimeOffset? installed, CancellationToken cancellationToken, IInstallRecords? records = null) =>
        StandaloneLog.ReadAsync(new HostFolders(null, _local.Root, null, null, null), Here.Root, installed, Store, records ?? Records, cancellationToken);

    public void Dispose()
    {
        _local.Dispose();
        Here.Dispose();
        OtherTree.Dispose();
    }
}
