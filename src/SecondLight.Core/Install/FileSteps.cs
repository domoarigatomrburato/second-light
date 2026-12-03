using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// A placed file, a file moved aside, a folder and a kept or left entry, resolved against the disk and the previous
/// install; it owns the entries the journal opens with, which only it adds to.
/// </summary>
/// <param name="paths">The game folder.</param>
/// <param name="prior">The previous install.</param>
/// <param name="releases">The previous install's entries of the plan's layer released, and the backup decisions they share.</param>
/// <param name="kind">What the plan is: its layer, and whether it takes the DLSS update's build over.</param>
internal sealed class FileSteps(InstallPaths paths, PriorInstall prior, PriorReleases releases, PlanKind kind)
{
    private readonly BackupDecisions _backups = releases.Backups;
    private readonly RecordLayer _layer = kind.Layer;
    private readonly List<RecordEntry> _carried = [];

    /// <summary>What the backups said: each one superseded.</summary>
    public IReadOnlyList<string> BackupNotes => _backups.Notes;

    /// <summary>The previous install's entries of the plan's layer released.</summary>
    public PriorReleases Releases => releases;

    private readonly HashSet<string> _folders = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The previous install's entries the new record opens with: those kept, and the originals still aside.</summary>
    public IReadOnlyList<RecordEntry> Carried => _carried;

    /// <summary>
    /// Carries every entry of the other layer outside <paramref name="named"/> as it is, as <see cref="KeepEntry"/> would, and
    /// those leading outside the game folder unchanged, never followed, with those of the plan's layer it keeps.
    /// </summary>
    public void CarryOtherLayer(IReadOnlySet<string> named)
    {
        _carried.AddRange(prior.Other(_layer).Where(entry => !named.Contains(entry.Key)).Select(entry => entry.Value.Entry));
        _carried.AddRange(prior.Outside.Where(entry => entry.Layer != _layer || kind.KeepsOutside(entry)));
    }

    public async Task<IReadOnlyList<InstallAction>> PlaceAsync(PlaceFile place, string full, CancellationToken cancellationToken) =>
        [.. FoldersOf(Path.GetDirectoryName(full)!), .. await WriteAsync(place, full, cancellationToken)];

    public async Task<IReadOnlyList<InstallAction>> AsideAsync(MoveAside aside, string full, CancellationToken cancellationToken)
    {
        string relative = paths.Relative(full);
        Prior? before = prior.At(full);
        FileFacts? current = await FileFacts.OfAsync(full, cancellationToken);
        if (current is null)
        {
            // Already out of the way: a backup the previous install kept behind the path stays as it is.
            KeepAside(relative, before);
            return [];
        }

        // Ours, or the game's original again behind its valid backup: held until commit, the backup kept.
        if (prior.IsOurs(before, full, current) || await _backups.IsOriginalAgainAsync(before, current, cancellationToken))
        {
            KeepAside(relative, before);
            return [HoldFile.Ours(before!.Entry)];
        }

        OriginalFile original = InstallPaths.Original(full, current, aside.Backup);
        return [.. await _backups.ClearBackupNameAsync(full, before, aside.Backup, cancellationToken), new MoveAsideFile(relative, original)];
    }

    /// <summary>
    /// The folders a pattern's files need, and the pattern. The previous install's files it stands for join
    /// <paramref name="named"/>: they are the download's to replace, never set aside.
    /// </summary>
    public IReadOnlyList<InstallAction> Pattern(PlacePattern pattern, string full, HashSet<string> named)
    {
        named.UnionWith(prior.Entries.Select(entry => entry.Key).Where(previous => pattern.Covers(full, previous, prior.Components)));
        return [.. FoldersOf(Path.GetDirectoryName(full)!), new WritePattern(paths.Relative(full))];
    }

    /// <summary>
    /// The previous install's entry at <paramref name="full"/>: kept as it is, which the new record carries; or left, off the
    /// record and on disk, as <see cref="PriorReleases.ReleaseAsync"/> leaves a file that is no longer ours.
    /// </summary>
    public async Task<IReadOnlyList<InstallAction>> EntryAsync(RecordedEntryStep step, string full, CancellationToken cancellationToken)
    {
        Prior before = prior.At(full)!;
        if (step is LeaveEntry)
        {
            return await Releases.ReleaseAsync(full, before, disowned: true, cancellationToken);
        }

        _carried.Add(before.Entry);
        return [];
    }

    /// <summary>The folder and its parents below the game folder that are not there yet, outermost first, each once.</summary>
    public List<InstallAction> FoldersOf(string full)
    {
        List<InstallAction> made = [];
        for (string? folder = full; folder is not null && paths.Relative(folder).Length > 0; folder = Path.GetDirectoryName(folder))
        {
            if (!Directory.Exists(folder) && _folders.Add(folder))
            {
                made.Insert(0, new MakeFolder(paths.Relative(folder)));
            }
        }

        return made;
    }

    // Over nothing, over our previous file, or over the game's file, which is backed up first.
    private async Task<IReadOnlyList<InstallAction>> WriteAsync(PlaceFile place, string full, CancellationToken cancellationToken)
    {
        Prior? before = prior.At(full);
        FileFacts? current = await FileFacts.OfAsync(full, cancellationToken);
        if (current is null)
        {
            return [new WriteNew(paths.Relative(full), place.Class, place.Facts, place.Source, before?.Entry.Original)];
        }

        // Ours, or the game's original again behind its valid backup: held until commit, the backup kept and nothing superseded;
        // a DLSS update's build that a route plan takes over is said by its version.
        bool ours = prior.IsOurs(before, full, current);
        if (ours || await _backups.IsOriginalAgainAsync(before, current, cancellationToken))
        {
            return [new ReplaceOurs(paths.Relative(full), place.Class, place.Facts, place.Source, before!.Entry) { TakesOver = ours && kind.InstallsDlss5 ? await ReplaceOurs.TakesOverAsync(before.Entry, full, cancellationToken) : null }];
        }

        return await _backups.BackUpThenWriteAsync(place, full, InstallPaths.Original(full, current, BackupKind.Backup), before, cancellationToken);
    }

    private void KeepAside(string relative, Prior? before)
    {
        if (before?.Entry is { State: EntryState.MovedAside } aside)
        {
            _carried.Add(aside);
        }
        else if (before?.Entry.Original is { } original)
        {
            _carried.Add(new(relative, EntryClass.Component, EntryState.MovedAside, null, original) { Layer = _layer });
        }
    }
}
