using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// Takes an open install over an earlier one back out, from its record alone: idempotent and resumable, so a second run
/// after a crash during the first finishes the job. The folder ends as it was before the install, the previous install's
/// record saved back. A fresh install's rollback is a removal (<see cref="RecordRemoval.RollBackAsync"/>), the same path that
/// finishes it after a crash. Never cancelled: stopping half way is what it repairs.
/// </summary>
/// <param name="disk">Makes the changes.</param>
/// <param name="outside">Undoes the changes outside the files the run added.</param>
/// <param name="logger">Where what was left, and why, is logged.</param>
internal sealed partial class InstallRollback(InstallDisk disk, IOutsideChanges outside, ILogger logger)
{
    /// <summary>
    /// Rolls back the transaction <paramref name="record"/> journals in <paramref name="installFolder"/>: state
    /// <see cref="RecordState.Removing"/> saved first, then each path's entries undone in reverse journal order,
    /// leftover temporary files removed, the folders it created removed when empty, and the previous install's record
    /// saved back with what the run added outside the files taken back out: what could not be stays on it.
    /// </summary>
    /// <returns>Where it stopped, when a file could not be removed or put back; null when everything was undone.</returns>
    /// <exception cref="IOException">The record could not be saved, or a change failed other than by a held file.</exception>
    public async Task<RollbackStop?> RunAsync(InstallRecord record, InstallRecord previous, string gameFolder, string installFolder)
    {
        if (record.State != RecordState.Removing)
        {
            record = record with { State = RecordState.Removing };
            await disk.SaveRecordAsync(installFolder, record, CancellationToken.None);
        }

        InstallPaths paths = new(gameFolder);
        Undoing undoing = new(record, installFolder, paths, logger);
        EntryWalk walk = new(record);
        await UndoEntriesAsync(record, walk, paths, undoing);
        await FolderCleanup.TemporaryFilesAsync(record, paths, installFolder, disk);
        await FolderCleanup.CreatedFoldersAsync(record, paths, disk, undoing.PriorFolders);
        await disk.SaveRecordAsync(installFolder, undoing.Stop is null ? await PreviousBackAsync(record, previous, paths, undoing) : walk.Current, CancellationToken.None);
        return undoing.Stop;
    }

    // A path outside the game folder is logged and stays on the record, never followed.
    private Task UndoEntriesAsync(InstallRecord record, EntryWalk walk, InstallPaths paths, Undoing undoing) =>
        new EntryUndo(disk, paths, new OwnedFiles(record, paths.GameFolder)).WalkAsync(walk, undoing.Prepare, undoing.AfterPathAsync, outside: null, logger, CancellationToken.None);

    // The previous install back, once what the run made outside its files that the previous one does not rely on is undone: the
    // run's own config edits (those it carried are the previous install's, which its record keeps), registrations and graphics
    // preferences. What could not be undone is added to what the previous install still releases, for the next transaction.
    private async Task<InstallRecord> PreviousBackAsync(InstallRecord record, InstallRecord previous, InstallPaths paths, Undoing undoing)
    {
        SharedRelease added = (Releases.Leftover(record, previous) ?? new([], [])) with { ConfigEdits = [.. record.ConfigEdits.Except(undoing.PriorEdits)] };
        if (await new OutsideUndo(disk, paths, outside).ReleaseAsync(added) is not { } left)
        {
            return previous;
        }

        SharedRelease releasing = previous.Releasing ?? new([], []);
        return previous with
        {
            Releasing = new([.. releasing.Registrations, .. left.Registrations], [.. releasing.GraphicsPreferences, .. left.GraphicsPreferences])
            {
                ConfigEdits = [.. releasing.ConfigEdits, .. left.ConfigEdits.Select(undoing.Back)],
            },
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rolling back, {Path} was {Result}")]
    private static partial void LogUndone(ILogger logger, string path, UndoResult result);

    /// <summary>One rollback's choices per path, against the previous install it returns to, and where it stopped.</summary>
    private sealed class Undoing(InstallRecord record, string installFolder, InstallPaths paths, ILogger logger)
    {
        private readonly PriorInstall _prior = PriorInstall.Before(record, installFolder, paths, logger);

        /// <summary>The config edits of the install it returns to, relative to its game folder: those the run carried.</summary>
        public IReadOnlyList<ConfigEdit> PriorEdits => _prior.ConfigEdits;

        /// <summary><paramref name="edit"/> as the record it returns to names it.</summary>
        public ConfigEdit Back(ConfigEdit edit) => _prior.Back(edit);

        /// <summary>The first file that could not be removed or put back; null while there is none.</summary>
        public RollbackStop? Stop { get; private set; }

        /// <summary>The folders the previous install created, which stay.</summary>
        public IReadOnlySet<string> PriorFolders => _prior.CreatedFolders;

        // An entry carried over unchanged is the previous install's, which stays; its original stays put too. One that held the
        // previous file beside it was placed again, if with the same bytes: it goes, and the held file comes back.
        public PathUndo Prepare(PathEntries at, string full)
        {
            Prior? previous = _prior.At(full);
            PathEntries undoable = at is { Placed: { } placed, Held: null } && previous is not null && placed == previous.Entry with { Path = placed.Path } ? at with { Placed = null } : at;
            return new(undoable, undoable.Placed?.Original is { } original && original != previous?.Entry.Original);
        }

        public Task AfterPathAsync(string full, IReadOnlyList<Undone> undone)
        {
            foreach (Undone done in undone.Where(done => !done.IsPlain))
            {
                LogUndone(logger, done.Entry.Path, done.Result);
            }

            Stop ??= undone.FirstOrDefault(done => !done.IsSettled) is { } stuck ? new(full, stuck.Error) : null;
            return Task.CompletedTask;
        }
    }
}

/// <summary>The rollback of an open install, over an earlier one or fresh, as a failed install and a recovery run it.</summary>
internal static partial class Rollbacks
{
    /// <summary>
    /// The rollback of <paramref name="record"/>: back to the install it was made over, or for a fresh install, its removal as a
    /// rollback. One that stopped on an error (the record could not be saved, a crash) is logged and given back as the stop.
    /// </summary>
    public static async Task<RollbackStop?> TryRunAsync(InstallDisk disk, IOutsideChanges outside, ILogger logger, InstallRecord record, string gameFolder, string installFolder)
    {
        try
        {
            return record.Previous is { } previous
                ? await new InstallRollback(disk, outside, logger).RunAsync(record, previous, gameFolder, installFolder)
                : await new RecordRemoval(disk, outside, logger).RollBackAsync(record, gameFolder, installFolder);
        }
        catch (Exception stopped) when (stopped is not OperationCanceledException)
        {
            LogStopped(logger, stopped, installFolder);
            return new(null, stopped);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The rollback in {Folder} stopped")]
    private static partial void LogStopped(ILogger logger, Exception failure, string folder);

}

/// <summary>Where a rollback stopped.</summary>
/// <param name="Path">The file it could not remove or put back; null when an error stopped the whole rollback.</param>
/// <param name="Error">The error, as Windows or the run gave it; null when there was none (the place was taken).</param>
internal sealed record RollbackStop(string? Path, Exception? Error);
