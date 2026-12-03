using Microsoft.Extensions.Time.Testing;
using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Install;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>A game folder and the tool's data folder, its record written by install's writer and read by its reader, its failure note in the per-game state.</summary>
/// <param name="files">The game folder's files.</param>
internal sealed class FolderBed(params IEnumerable<TreeFile> files) : IDisposable
{
    /// <summary>A note of an install the network stopped.</summary>
    public static readonly FailureNote Note = new(
        new DateTimeOffset(2026, 11, 27, 10, 30, 0, TimeSpan.Zero),
        FailureOperation.Install,
        FailureKind.Network,
        new FailureCause(NetErrorKind.Timeout, "github.com"),
        "ReShade could not be downloaded.",
        FailureOutcome.RolledBack,
        RouteId.Native,
        "1.2.3",
        null);

    private readonly GameTree _data = new("data");

    public GameTree Game { get; } = GameTree.Of(files);

    private GameStateStore Store => new(_data.Root, new FakeTimeProvider());

    /// <summary>Writes a record of <paramref name="entries"/>; with <paramref name="update"/>, of the DLSS update's layer and no replay, as the update alone writes one.</summary>
    public FolderBed Record(bool update, params RecordEntry[] entries)
    {
        InstallRecord record = Recorded.Install("", entries.Select(entry => update ? entry with { Layer = RecordLayer.DlssUpdate } : entry));
        Recorded.Plant(Game.Root, update ? record with { Route = null, Choices = null, Game = new RecordedGame(record.Game.Executables) } : record);
        return this;
    }

    /// <summary>Keeps <see cref="Note"/> as the folder's failure note.</summary>
    public FolderBed KeepNote()
    {
        FailureNotes.Keep(Store, GameIdentity.Of(Game.Root), Note, CancellationToken.None);
        return this;
    }

    /// <summary>The folder's evidence, its record read through <paramref name="records"/> (install's reader when null).</summary>
    public Task<EvidenceReading<FolderEvidence>> ReadAsync(CancellationToken cancellationToken, IInstallRecords? records = null) =>
        FolderReader.ReadAsync(Game.Root, records ?? Recorded.Reader(), Store, new SharedListings(), cancellationToken);

    public void Dispose()
    {
        Game.Dispose();
        _data.Dispose();
    }
}
