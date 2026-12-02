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
        (RecordedInstall? recorded, DlssRefusal? stopped) = await parts.FinishedRecordAsync(gameFolder, game.RecordFolder, "DlssRestoreRunning", cancellationToken);
        if (stopped is not null)
        {
            return new() { Refusal = stopped };
        }

        // Read from the record the take-back will take back from: one an earlier run left open finished first.
        IReadOnlyList<RestoreRow> rows = await RestoreRow.ReadAsync(gameFolder, recorded, families, cancellationToken);
        return await TakeBackAsync(gameFolder, game.RecordFolder, rows, cancellationToken);
    }

    // Install's taking back of the rows' entries, then each reported; its running and record refusals come first, so a game
    // running is refused before there is found to be nothing to take back.
    private async Task<DlssRestoreOutcome> TakeBackAsync(string gameFolder, string installFolder, IReadOnlyList<RestoreRow> rows, CancellationToken cancellationToken)
    {
        UninstallOutcome outcome = await parts.TakeBack.RunAsync(gameFolder, installFolder, parts.ToolVersion, RecordLayer.DlssUpdate, [.. rows.Select(row => row.Entry.Path)], cancellationToken);
        return outcome switch
        {
            UninstallFinished when rows.Count == 0 => new() { Refusal = new(DlssRefusalKind.Nothing, Texts.Text("DlssRestoreNone")) },
            UninstallFinished finished => new() { Restored = await ReportAsync(rows, finished.Released, cancellationToken) },
            _ => new() { Refusal = Stopped(outcome, gameFolder) },
        };
    }

    private static async Task<IReadOnlyList<RestoredRuntime>> ReportAsync(IReadOnlyList<RestoreRow> rows, IReadOnlyList<Undone> released, CancellationToken cancellationToken)
    {
        Dictionary<string, Undone> done = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (Undone undone in released)
        {
            done[RecordPaths.Key(undone.Entry.Path)] = undone;
        }

        List<RestoredRuntime> restored = [];
        foreach (RestoreRow row in rows)
        {
            restored.Add(await row.ReportAsync(done.GetValueOrDefault(RecordPaths.Key(row.Entry.Path)), cancellationToken));
        }

        return restored;
    }

    // Why a take-back that did not finish stopped, in the restore's words.
    private static DlssRefusal Stopped(UninstallOutcome outcome, string gameFolder) => outcome switch
    {
        UninstallRefused { Reason: UninstallRefusal.GameRunning, Program: { } program } => new(DlssRefusalKind.Running, Texts.Format("DlssRestoreRunning", Path.GetFileName(program))),
        UninstallRefused { Reason: UninstallRefusal.GameRunning } running => new(DlssRefusalKind.Running, running.Text),
        UninstallRefused { Reason: UninstallRefusal.BackupChanged } changed => new(DlssRefusalKind.BackupChanged, changed.Text),
        UninstallRefused other => new(DlssRefusalKind.Record, other.Text),
        UninstallFailed failed => DlssJobParts.Failure(failed.Note, gameFolder, "DlssRestoreReplaceRefused"),
        _ => throw new InvalidOperationException($"a restore does not end as {outcome}"),
    };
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
    /// <summary>The DLSS update's entries keeping an original, of <paramref name="families"/>, as the disk is now.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<RestoreRow>> ReadAsync(string gameFolder, RecordedInstall? recorded, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        InstallPaths paths = new(gameFolder);
        List<RestoreRow> rows = [];
        foreach (RecordEntry entry in recorded?.Record?.Placed.Where(entry => entry.Layer == RecordLayer.DlssUpdate && entry.Original is not null) ?? [])
        {
            if (RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is { } family && families.Contains(family))
            {
                string full = paths.Full(entry.Path);
                rows.Add(paths.Contains(full)
                    ? new(entry, family, full, File.Exists(full), await RuntimeVersions.ReadX64Async(full, cancellationToken) ?? "")
                    : new(entry, family, null, false, ""));
            }
        }

        return rows;
    }

    /// <summary>The restore table's row for this entry from <paramref name="done"/>, what the take-back did with it; the versions are the files' as they now are.</summary>
    public async Task<RestoredRuntime> ReportAsync(Undone? done, CancellationToken cancellationToken)
    {
        string path = Entry.Path;
        if (Full is null || done is null)
        {
            return new(Family, path, Texts.Format("UninstallLineOutside", path), false);
        }

        string now = UpdateFiles.Shown(await RuntimeVersions.ReadX64Async(Full, cancellationToken) ?? "");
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
