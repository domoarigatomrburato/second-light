using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>The DLSS update's reads and jobs, built per call over the process-wide pieces.</summary>
/// <param name="host">The process's seams.</param>
/// <param name="sources">The network client and the download cache.</param>
/// <param name="folders">The records, state and shared places the jobs write through.</param>
/// <param name="records">Reads the records.</param>
internal sealed class DlssJobs(ServiceHost host, JobSources sources, FolderJobs folders, InstallRecords records)
{
    /// <summary>The runtimes of <paramref name="game"/> with their states, read with the record in its install folder.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<GameRuntimeStates> ReadRuntimesAsync(GameEntry game, CancellationToken cancellationToken)
    {
        string installFolder = Path.GetFullPath(game.RecordFolder);
        RecordedInstall? recorded = await records.FindAsync(installFolder, cancellationToken);
        return await RuntimeStateReader.ReadAsync(game.Folder, installFolder, recorded, host.Loggers.CreateLogger<GameService>(), cancellationToken);
    }

    /// <summary>NVIDIA's newest runtimes, in a new run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<NewestRuntimes> NewestRuntimesAsync(CancellationToken cancellationToken) => sources.Nvidia(cancellationToken).Stamps.GetAsync(cancellationToken);

    /// <summary>The DLSS update of <paramref name="request"/>'s game, in a new run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public Task<DlssUpdateOutcome> UpdateDlssAsync(DlssUpdateRequest request, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, NvidiaRuntimes runtimes) = sources.Nvidia(cancellationToken);
        return new DlssUpdate(folders.Dlss(), stamps, runtimes, sources.Files()).RunAsync(request, progress, cancellationToken);
    }

    /// <summary>Restore original of <paramref name="families"/> of <paramref name="game"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public Task<DlssRestoreOutcome> RestoreDlssAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken) =>
        new DlssRestore(folders.Dlss()).RunAsync(game, families, cancellationToken);

}
