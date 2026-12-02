using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.State;

namespace SecondLight.Core.Install;

/// <summary>What a layer's taking back says, as the uninstall would say it of the same entries, and what it ends as.</summary>
/// <param name="logger">Where each line is logged.</param>
/// <param name="lines">Where each line is said; null for nowhere.</param>
internal sealed class TakeBackReport(ILogger logger, IProgress<string>? lines)
{
    /// <summary>
    /// The report of <paramref name="committed"/>: a line per entry released and per graphics preference put back; then, for the
    /// DLSS 5 install taken back (<paramref name="dlss5"/>), its runtime artifacts and created folders removed, and the per-game
    /// state dropped.
    /// </summary>
    /// <exception cref="IOException">A runtime artifact or a folder could not be removed other than by a held file.</exception>
    public async Task<UninstallFinished> SayAsync(InstallCommitted committed, Dlss5Leftovers? dlss5)
    {
        UninstallReport report = new(logger, lines);
        foreach (Undone done in committed.Released)
        {
            (string? line, bool counts) = UninstallReport.LineOf(done);
            report.Say(line, counts);
        }

        foreach (GraphicsPreferenceEdit edit in committed.PreferencesRestored)
        {
            report.Say(Texts.Format("UninstallLinePreference", Path.GetFileName(edit.Program)), counts: true);
        }

        if (dlss5 is not null)
        {
            await dlss5.RemoveAsync(report);
        }

        return report.Finished(outsideKept: false);
    }

    /// <summary>A take-back that did not commit, as an uninstall's outcome.</summary>
    public static UninstallOutcome Stopped(InstallOutcome outcome) => outcome switch
    {
        InstallFailed failed => new UninstallFailed(failed.Note),
        InstallRefused { Reason: InstallRefusal.RecordUnreadable } refused => new UninstallRefused(UninstallRefusal.RecordUnreadable) { Problem = refused.Problem },
        InstallRefused { Reason: InstallRefusal.RecordOutsideGameFolder } => new UninstallRefused(UninstallRefusal.RecordOutsideGameFolder),
        InstallRefused refused => new UninstallRefused(UninstallRefusal.TransactionRefused) { Transaction = refused },
        _ => throw new InvalidOperationException($"a take-back does not end as {outcome}"),
    };
}

/// <summary>What the DLSS 5 install leaves that its taking back removes after the commit, as the uninstall does.</summary>
/// <param name="Before">The record before the take-back.</param>
/// <param name="Paths">Its game folder.</param>
/// <param name="InstallFolder">The install folder, full.</param>
/// <param name="Disk">Makes the changes.</param>
/// <param name="Store">The per-game state, dropped.</param>
internal sealed record Dlss5Leftovers(InstallRecord Before, InstallPaths Paths, string InstallFolder, InstallDisk Disk, GameStateStore Store)
{
    /// <summary>What the install <paramref name="recorded"/> holds leaves, removed through <paramref name="disk"/>.</summary>
    public static Dlss5Leftovers Of(RecordedInstall recorded, string installFolder, InstallDisk disk, GameStateStore store) =>
        new(recorded.Record!, new InstallPaths(recorded.GameFolder!), installFolder, disk, store);

    /// <summary>The helper folder, the runtime logs and the created folders removed, then the per-game state dropped.</summary>
    /// <exception cref="IOException">A runtime artifact or a folder could not be removed other than by a held file.</exception>
    public async Task RemoveAsync(UninstallReport report)
    {
        RuntimeLeftovers leftovers = new(Before, Paths, InstallFolder, Disk, report);
        await leftovers.HelperFolderAsync();
        await leftovers.LogsAsync();
        await FolderCleanup.CreatedFoldersAsync(Before, Paths, Disk, new HashSet<string>());
        Store.Drop(GameIdentity.Of(InstallFolder), CancellationToken.None);
    }
}
