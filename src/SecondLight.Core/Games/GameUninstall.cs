using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>
/// The service's uninstall of a game under the job lock: the DLSS 5 install's layer taken back, and a cancellation, while waiting
/// or between two paths, that says what the record still lists.
/// </summary>
/// <param name="takeBack">Install's taking back, its lines said as reached.</param>
/// <param name="records">Reads the record once the uninstall stopped.</param>
/// <param name="toolVersion">The build running, as the record names it.</param>
internal sealed class GameUninstall(LayerTakeBack takeBack, IInstallRecords records, string toolVersion)
{
    /// <summary>The DLSS 5 uninstall of <paramref name="game"/>, from the record in its install folder, run through <paramref name="runs"/>.</summary>
    /// <exception cref="UninstallCancelledException">The token was cancelled: what the record still lists is said.</exception>
    /// <exception cref="JobLockRefusedException">Another copy of the tool running as administrator holds the job lock: no job ran.</exception>
    public async Task<UninstallOutcome> RunAsync(GameEntry game, LockedRuns runs, CancellationToken cancellationToken)
    {
        try
        {
            return await runs.RunAsync(
                GameService.Jobs.Uninstall,
                game,
                () => takeBack.RemoveDlss5Async(game.FullFolder, game.RecordFolder, toolVersion, cancellationToken),
                cancellationToken);
        }
        catch (OperationCanceledException cancelled) when (cancellationToken.IsCancellationRequested)
        {
            RecordedInstall? recorded = await records.FindAsync(game.RecordFolder, CancellationToken.None);
            throw new UninstallCancelledException([.. recorded?.Record?.Entries.Select(entry => entry.Path) ?? []], cancelled);
        }
    }
}
