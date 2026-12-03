using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// Restore original for one game (dlss-updates.md, "Restore original"): install's taking back of the DLSS update layer for the
/// entries of the families asked, driven by the record and the backups, its own running and record refusals first. Each entry is
/// reported in the restore table's words, from what the take-back did with it and the versions read from the files.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class DlssRestore(DlssJobParts parts)
{
    /// <summary>Puts back the game's own runtimes of <paramref name="families"/>, each named (none is not every one here).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<DlssRestoreOutcome> RunAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        string gameFolder = RecordPaths.Folder(game.Folder);
        (FinishedRecord? finished, DlssRefusal? refusal) = await RecordAsync(gameFolder, game.RecordFolder, cancellationToken);
        if (refusal is not null)
        {
            return new() { Refusal = refusal };
        }

        return await TakeBackAsync(gameFolder, game.RecordFolder, finished!, families, cancellationToken);
    }

    // The rows read from the record the take-back will take back from (one an earlier run left open finished first), install's
    // taking back of their entries, then each reported.
    private async Task<DlssRestoreOutcome> TakeBackAsync(string gameFolder, string installFolder, FinishedRecord finished, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        PlacedEntry[] placed = [.. PlacedEntries.Of(finished.Recorded, RecordLayer.DlssUpdate)];
        IReadOnlyList<RestoreRow> rows = await RestoreRow.ReadAsync(placed, families, cancellationToken);
        TakeBackOutcome taken = await parts.TakeBack.TakeBackAsync(installFolder, parts.ToolVersion, finished, Kind, placed, RestoreRow.Paths(rows), cancellationToken);
        return await RestoreReport.OfAsync(taken, rows, gameFolder, cancellationToken);
    }

    // The DLSS update's layer taken back, a cancellation said in the restore's words.
    private static TakeBackKind Kind => PlanKind.TakeBack(RecordLayer.DlssUpdate, Texts.Text("DlssRestoreCancelled"));

    // A program running refuses it first, so an open record is never recovered beside the game; then the record past one an
    // earlier run left open, its failure in install's words, the record's refusal in the uninstall's.
    private async Task<(FinishedRecord? Finished, DlssRefusal? Refusal)> RecordAsync(string gameFolder, string installFolder, CancellationToken cancellationToken) =>
        parts.Refusals.GameRunning(gameFolder, installFolder) is { } running
            ? (null, DlssJobParts.Running(running, RunningTextId))
            : await parts.FinishedRecordAsync(gameFolder, installFolder, RunningTextId, RestoreReport.Said, cancellationToken);

    private const string RunningTextId = "DlssRestoreRunning";
}

/// <summary>Restore original's take-back in the restore table's words.</summary>
internal static class RestoreReport
{
    /// <summary>Each row from what <paramref name="taken"/> did with its entry, or why it stopped.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<DlssRestoreOutcome> OfAsync(TakeBackOutcome taken, IReadOnlyList<RestoreRow> rows, string gameFolder, CancellationToken cancellationToken) => taken switch
    {
        { Outcome: null or InstallCommitted } when rows.Count == 0 => new() { Refusal = new(DlssRefusalKind.Nothing, Texts.Text("DlssRestoreNone")) },
        { Outcome: null } => new() { Restored = await RestoredAsync(rows, [], cancellationToken) },
        { Outcome: InstallCommitted committed } => new() { Restored = await RestoredAsync(rows, committed.Released, cancellationToken) },
        { Outcome: InstallFailed failed } => new() { Refusal = DlssJobParts.Failure(failed, gameFolder, "DlssRestoreReplaceRefused") },
        { Outcome: InstallRefused refused } => new() { Refusal = Said(refused) },
        _ => throw new InvalidOperationException($"a restore does not end as {taken.Outcome}"),
    };

    /// <summary>A refusal of the take-back, the record's or a changed backup's, in the uninstall's words, as a layer's taking back says it.</summary>
    public static DlssRefusal Said(InstallRefused refused) =>
        new(refused.Reason == InstallRefusal.BackupChanged ? DlssRefusalKind.BackupChanged : DlssRefusalKind.Record, TakeBackReport.Refused(refused).Text);

    private static async Task<IReadOnlyList<RestoredRuntime>> RestoredAsync(IReadOnlyList<RestoreRow> rows, IReadOnlyList<Undone> released, CancellationToken cancellationToken)
    {
        Dictionary<string, Undone> done = [with(RecordPaths.Comparer)];
        foreach (Undone undone in released)
        {
            done[undone.Entry.Path] = undone;
        }

        List<RestoredRuntime> restored = [];
        foreach (RestoreRow row in rows)
        {
            restored.Add(await row.ReportAsync(done.GetValueOrDefault(row.Entry.Path), cancellationToken));
        }

        return restored;
    }
}

/// <summary>
/// One entry restore original takes back, as the disk was before: what the take-back cannot tell afterwards (whether a file was
/// there, and its version). An entry leading outside the game folder is never followed: dropped with the layer, as the take-back
/// drops it.
/// </summary>
/// <param name="Entry">The entry, as recorded.</param>
/// <param name="Family">Its runtime's family.</param>
/// <param name="Full">Its full path; null for an entry leading outside the game folder.</param>
/// <param name="Existed">Whether a file was at the path.</param>
/// <param name="WasVersion">The version of the file there; empty when none, or unreadable.</param>
internal sealed record RestoreRow(RecordEntry Entry, RuntimeFamily Family, string? Full, bool Existed, string WasVersion)
{
    /// <summary>The DLSS update's entries <paramref name="placed"/> keeping an original, of <paramref name="families"/>, as the disk is now.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<RestoreRow>> ReadAsync(IEnumerable<PlacedEntry> placed, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        List<RestoreRow> rows = [];
        foreach ((RecordEntry entry, string? full) in placed.Where(at => at.Entry.Original is not null))
        {
            if (RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is { } family && families.Contains(family))
            {
                rows.Add(await RowAsync(entry, family, full, cancellationToken));
            }
        }

        return rows;
    }

    /// <summary>The paths of <paramref name="rows"/>' entries, as recorded: what the take-back takes back.</summary>
    public static IReadOnlyCollection<string> Paths(IReadOnlyList<RestoreRow> rows) => [.. rows.Select(row => row.Entry.Path)];

    // The entry's row as the disk is now; one leading outside the game folder is never read.
    private static async Task<RestoreRow> RowAsync(RecordEntry entry, RuntimeFamily family, string? full, CancellationToken cancellationToken) =>
        full is not null
            ? new(entry, family, full, File.Exists(full), await Executable.X64VersionAsync(full, cancellationToken) ?? "")
            : new(entry, family, null, false, "");

    /// <summary>The restore table's row for this entry from <paramref name="done"/>, what the take-back did with it; the versions are the files' as they now are.</summary>
    public async Task<RestoredRuntime> ReportAsync(Undone? done, CancellationToken cancellationToken)
    {
        string path = Entry.Path;
        if (Full is null || done is null)
        {
            return new(Family, path, Texts.Format("UninstallLineOutside", path), false);
        }

        string now = UpdateFiles.Shown(await Executable.X64VersionAsync(Full, cancellationToken) ?? "");
        (string report, bool restored) = done.Result switch
        {
            UndoResult.Restored when Existed => (Texts.Format("DlssRestoredFrom", UpdateFiles.Shown(WasVersion), now), true),
            UndoResult.Restored => (Texts.Format("DlssRestoredMissing", now), true),
            UndoResult.AlreadyOriginal => (Texts.Format("DlssRestoredAlreadyBack", now), false),
            UndoResult.Superseded => (Texts.Format("DlssRestoredChanged", path, now, Path.GetFileName(done.Superseded!.Full)), false),
            UndoResult.BackupLeft => (Texts.Format("DlssRestoredBackupLeft", path, Path.GetFileName(RecordPaths.BackupOf(Full, Entry.Original!.Backup))), false),
            UndoResult.OriginalGone when Existed => (Texts.Format("DlssRestoredBackupGone", path), false),
            UndoResult.OriginalGone => (Texts.Format("DlssBothGone", path), false),
            _ => (Texts.Format("DlssRestoredAnotherStays", path, now), false),
        };
        return new(Family, path, report, restored);
    }
}
