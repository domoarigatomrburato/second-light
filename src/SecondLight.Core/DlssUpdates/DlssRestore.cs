using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// Restore original for one game (dlss-updates.md, "Restore original"): the running guard, then install's taking back of the DLSS
/// update layer for the entries of the families asked, driven by the record and the backups. Each entry is reported in the
/// restore table's words, from the disk as it was before and the versions read from the files.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class DlssRestore(DlssJobParts parts)
{
    /// <summary>Puts back the game's own runtimes of <paramref name="families"/> (every family when empty).</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<DlssRestoreOutcome> RunAsync(GameEntry game, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        string gameFolder = RecordPaths.Folder(game.Folder);
        string installFolder = Path.GetFullPath(game.RecordFolder);
        (IReadOnlyList<RestoreRow> taken, DlssRefusal? refusal) = await RowsAsync(gameFolder, installFolder, families, cancellationToken);
        if (refusal is not null)
        {
            return new() { Refusal = refusal };
        }

        return await TakeBackAsync(gameFolder, installFolder, taken, cancellationToken);
    }

    // Install's taking back of the DLSS update's entries asked, then each reported as the disk is after it.
    private async Task<DlssRestoreOutcome> TakeBackAsync(string gameFolder, string installFolder, IReadOnlyList<RestoreRow> taken, CancellationToken cancellationToken)
    {
        RefusedChange refused = new();
        UninstallOutcome outcome = await parts.TakeBack(refused).RunAsync(gameFolder, installFolder, parts.ToolVersion, RecordLayer.DlssUpdate, [.. taken.Select(row => row.Entry.Path)], cancellationToken);
        return outcome is UninstallFinished
            ? new() { Restored = await ReportAsync(taken, cancellationToken) }
            : new() { Refusal = Stopped(outcome, refused, gameFolder, installFolder) };
    }

    private static async Task<IReadOnlyList<RestoredRuntime>> ReportAsync(IReadOnlyList<RestoreRow> taken, CancellationToken cancellationToken)
    {
        List<RestoredRuntime> restored = [];
        foreach (RestoreRow row in taken)
        {
            restored.Add(await row.ReportAsync(cancellationToken));
        }

        return restored;
    }

    // The entries to take back, as the disk is now; or the running guard's refusal, the record's, or nothing to take back.
    private async Task<(IReadOnlyList<RestoreRow> Rows, DlssRefusal? Refusal)> RowsAsync(string gameFolder, string installFolder, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        if (parts.Running(gameFolder, installFolder, "DlssRestoreRunning") is { } running)
        {
            return ([], running);
        }

        RecordedInstall? recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        if (InstallChecks.RecordRefusal(new(gameFolder), recorded) is { } refusedRecord)
        {
            return ([], DlssJobParts.Refused(refusedRecord));
        }

        IReadOnlyList<RestoreRow> rows = await RestoreRow.ReadAsync(gameFolder, recorded, families, cancellationToken);
        return (rows, rows.Count == 0 ? new(DlssRefusalKind.Nothing, Texts.Text("DlssRestoreNone")) : null);
    }

    // Why a take-back that did not finish stopped, in the restore's words.
    private DlssRefusal Stopped(UninstallOutcome outcome, RefusedChange refused, string gameFolder, string installFolder) => outcome switch
    {
        UninstallRefused { Reason: UninstallRefusal.GameRunning } running => parts.Running(gameFolder, installFolder, "DlssRestoreRunning") ?? new(DlssRefusalKind.Running, running.Text),
        UninstallRefused { Reason: UninstallRefusal.BackupChanged } changed => new(DlssRefusalKind.BackupChanged, changed.Text),
        UninstallRefused other => new(DlssRefusalKind.Record, other.Text),
        UninstallFailed failed => DlssJobParts.Failure(new InstallFailed(failed.Note), refused, gameFolder, "DlssRestoreReplaceRefused"),
        _ => throw new InvalidOperationException($"a restore does not end as {outcome}"),
    };
}

/// <summary>One entry restore original takes back, as the disk was before: whether the file is ours, the game's original again or another, and the backup's state.</summary>
internal sealed record RestoreRow(RecordEntry Entry, RuntimeFamily Family, string Full, FileFacts? File, string WasVersion, bool BackupExists, bool BackupValid)
{
    /// <summary>The DLSS update's entries of <paramref name="families"/> (every family when empty) as the disk is now.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<RestoreRow>> ReadAsync(string gameFolder, RecordedInstall? recorded, IReadOnlyCollection<RuntimeFamily> families, CancellationToken cancellationToken)
    {
        InstallPaths paths = new(gameFolder);
        List<RestoreRow> rows = [];
        foreach (RecordEntry entry in recorded?.Record?.Placed.Where(entry => entry.Layer == RecordLayer.DlssUpdate && entry.Original is not null) ?? [])
        {
            if (RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is { } family && (families.Count == 0 || families.Contains(family)))
            {
                rows.Add(await ReadAsync(paths, entry, family, cancellationToken));
            }
        }

        return rows;
    }

    private static async Task<RestoreRow> ReadAsync(InstallPaths paths, RecordEntry entry, RuntimeFamily family, CancellationToken cancellationToken)
    {
        string full = paths.Full(entry.Path);
        string backup = RecordPaths.BackupOf(full, entry.Original!.Backup);
        bool backupExists = System.IO.File.Exists(backup);
        return new(
            entry,
            family,
            full,
            await FileFacts.OfAsync(full, cancellationToken),
            await RuntimeVersions.ReadX64Async(full, cancellationToken) ?? "",
            backupExists,
            backupExists && await entry.Original.Facts.IsAtAsync(backup, cancellationToken));
    }

    private bool Ours => Entry.Written?.Matches(File) == true;

    private bool OriginalAgain => Entry.Original!.Facts.Matches(File);

    // The restore table's row for this entry, read after the commit: the versions are the files' as they now are.
    public async Task<RestoredRuntime> ReportAsync(CancellationToken cancellationToken)
    {
        string path = Entry.Path;
        string now = UpdateFiles.Shown(await RuntimeVersions.ReadX64Async(Full, cancellationToken) ?? "");
        (string report, bool restored) = (BackupValid, BackupExists) switch
        {
            (true, _) when File is null => (Texts.Format("DlssRestoredMissing", now), true),
            (true, _) when Ours => (Texts.Format("DlssRestoredFrom", UpdateFiles.Shown(WasVersion), now), true),
            (true, _) when OriginalAgain => (Texts.Format("DlssRestoredAlreadyBack", now), false),
            (true, _) => (Texts.Format("DlssRestoredChanged", path, now, await SupersededAsync(cancellationToken)), false),
            (false, true) => (Texts.Format("DlssRestoredBackupLeft", path, Path.GetFileName(RecordPaths.BackupOf(Full, Entry.Original!.Backup))), false),
            _ when File is null => (Texts.Format("DlssBothGone", path), false),
            _ when Ours => (Texts.Format("DlssRestoredBackupGone", path), false),
            _ when OriginalAgain => (Texts.Format("DlssRestoredAlreadyBack", now), false),
            _ => (Texts.Format("DlssRestoredAnotherStays", path, now), false),
        };
        return new(Family, path, report, restored);
    }

    // The name the earlier original was superseded to.
    private async Task<string> SupersededAsync(CancellationToken cancellationToken) =>
        await SupersededNames.HoldingAsync(Full, Entry.Path, name => OwnedFiles.IsOriginalAsync(Entry, name, cancellationToken)) is { } superseded
            ? Path.GetFileName(superseded.Full)
            : Path.GetFileName(InstallPaths.SupersededOf(Full, 1));
}
