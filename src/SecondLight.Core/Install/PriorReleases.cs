using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// What becomes of an entry of the previous install the new one no longer names, of the plan's own layer: the other layer's are
/// kept (install.md, "Layers"). Read-only; it keeps what became of each, as the uninstall would say it of the same entry.
/// </summary>
/// <param name="paths">The game folder.</param>
/// <param name="prior">The previous install.</param>
/// <param name="backups">The backup decisions.</param>
/// <param name="layer">The plan's layer.</param>
internal sealed class PriorReleases(InstallPaths paths, PriorInstall prior, BackupDecisions backups, RecordLayer layer)
{
    private readonly List<Undone> _released = [];

    /// <summary>What became of each previous entry released.</summary>
    public IReadOnlyList<Undone> Released => _released;

    /// <summary>The previous install's entries of the plan's layer outside <paramref name="named"/>, each released as <see cref="ReleaseAsync"/> says.</summary>
    public async Task<List<InstallAction>> ReleasedAsync(IReadOnlySet<string> named, CancellationToken cancellationToken)
    {
        List<InstallAction> released = [];
        foreach ((string full, Prior before) in prior.Entries.Where(entry => entry.Value.Entry.Layer == layer && !named.Contains(entry.Key)))
        {
            released.AddRange(await ReleaseAsync(full, before, disowned: false, cancellationToken));
        }

        return released;
    }

    /// <summary>
    /// An entry of the previous install the new one does not name: our file, still ours, is held until commit; the game's
    /// original comes back from a valid backup where nothing else is; a file the game replaced since stays, its stale backup
    /// superseded; the game's original again stays, its redundant backup held until commit. A <paramref name="disowned"/> entry
    /// (<see cref="LeaveEntry"/>) is taken for a file not ours whatever its content.
    /// </summary>
    public async Task<IReadOnlyList<InstallAction>> ReleaseAsync(string full, Prior before, bool disowned, CancellationToken cancellationToken)
    {
        FileFacts? current = await FileFacts.OfAsync(full, cancellationToken);
        bool ours = !disowned && prior.IsOurs(before, full, current);
        bool restorable = await prior.IsBackupValidAsync(before, cancellationToken);
        if (before.Entry.Original is not null && !restorable)
        {
            backups.OriginalLost(before.Entry.Path);
        }

        (IReadOnlyList<InstallAction> actions, Undone done) = restorable ? Restoring(full, before.Entry, ours, current) : Unrestorable(full, before.Entry, ours, current);
        _released.Add(done);
        return actions;
    }

    // A valid backup: the original back where ours or nothing is; the file left, the backup superseded, where the game put
    // another; where it put the original back, the file left and the backup, the same bytes, held until commit.
    private (IReadOnlyList<InstallAction>, Undone) Restoring(string full, RecordEntry entry, bool ours, FileFacts? current)
    {
        OriginalFile original = entry.Original!;
        if (ours || current is null)
        {
            RestoreOriginal back = new(entry.Path, original, null);
            return (ours ? [HoldFile.Ours(entry), back] : [back], new(entry, UndoResult.Restored));
        }

        if (original.Facts.Matches(current))
        {
            return ([HoldFile.Untrusted(paths.Relative(RecordPaths.BackupOf(full, original.Backup)))], new(entry, UndoResult.Restored));
        }

        RestoreOriginal superseded = backups.Supersede(full, original);
        return ([superseded], new(entry, UndoResult.Superseded) { Note = backups.Notes[^1] });
    }

    // No valid backup, or no original: ours goes, anything else stays.
    private static (IReadOnlyList<InstallAction>, Undone) Unrestorable(string full, RecordEntry entry, bool ours, FileFacts? current) =>
        (ours ? [HoldFile.Ours(entry)] : [], new(entry, UnrestorableResult(full, entry, ours, current)));

    // What the uninstall says of it: removed, or with an original whose backup is gone or not what was recorded, that the game's
    // original is gone; a file the game's original again, the backup beside it left as it is.
    private static UndoResult UnrestorableResult(string full, RecordEntry entry, bool ours, FileFacts? current)
    {
        if (entry.Original is not { } original)
        {
            return ours ? UndoResult.Done : current is null ? UndoResult.AlreadyGone : UndoResult.LeftChanged;
        }

        if (original.Facts.Matches(current))
        {
            return File.Exists(RecordPaths.BackupOf(full, original.Backup)) ? UndoResult.BackupLeft : UndoResult.Restored;
        }

        return ours || current is null ? UndoResult.OriginalGone : UndoResult.LeftChanged;
    }
}
