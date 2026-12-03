using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>What a cancelled uninstall tells its caller: the paths its record still lists, read once the job stopped.</summary>
internal static class UninstallLeft
{
    /// <summary>
    /// The uninstall of <paramref name="game"/> cancelled by <paramref name="cancelled"/>: what its record still lists, read now,
    /// and how a taking back that rolled back ended. A record that cannot be read lists nothing: the read reports it, never throws.
    /// </summary>
    public static async Task<UninstallCancelledException> CancelledAsync(InstallRecords records, GameEntry game, OperationCanceledException cancelled)
    {
        RecordedInstall? recorded = await records.FindAsync(game.RecordFolder, CancellationToken.None);
        return new([.. recorded?.Record?.Entries.Select(entry => entry.Path) ?? []], (cancelled as InstallCancelledException)?.Failed, cancelled);
    }
}
