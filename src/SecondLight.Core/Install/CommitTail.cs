using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The tail of a commit, live or finished after a crash, one path for both: its held files deleted; what the DLSS 5 install taken
/// back left beside its entries removed; what the committed record releases released; once nothing is left, the per-game state
/// of the DLSS 5 install taken back dropped; then the record saved, or deleted when nothing is left on it (a layer taken back,
/// the last). The leftovers stay on the record until the state goes, so each step, run again after a crash or by the next
/// transaction, finds less to do. Never cancelled: the install has committed.
/// </summary>
/// <param name="paths">The record's game folder.</param>
/// <param name="disk">Makes the changes.</param>
/// <param name="installFolder">Where the record is.</param>
/// <param name="outside">Releases what the record still releases outside the game folder.</param>
/// <param name="failures">Drops the per-game state with the DLSS 5 install.</param>
/// <param name="logger">Where held files and logs left are logged.</param>
internal sealed class CommitTail(InstallPaths paths, InstallDisk disk, string installFolder, IOutsideChanges outside, Failures failures, ILogger logger)
{
    private readonly List<GraphicsPreferenceEdit> _restored = [];
    private readonly List<string> _removed = [];
    private readonly List<string> _held = [];

    /// <summary>The graphics preferences put back, which a live commit's outcome reports.</summary>
    public IReadOnlyList<GraphicsPreferenceEdit> Restored => _restored;

    /// <summary>The logs of the DLSS 5 install taken back removed, relative to the game folder, which a live commit's outcome reports.</summary>
    public IReadOnlyList<string> Removed => _removed;

    /// <summary>The entries whose held file another program kept, relative to the game folder: left on the record.</summary>
    public IReadOnlyList<string> HeldLeft => _held;

    /// <summary>Whether the record still names changes outside the folder's files it could not release.</summary>
    public bool OutsideKept { get; private set; }

    /// <summary>Finishes the commit of <paramref name="record"/>.</summary>
    /// <returns>The first held file another program kept, with the error Windows gave; null when every one went.</returns>
    /// <exception cref="IOException">The record could not be saved, or a change failed other than by a held file.</exception>
    public async Task<FileHeldException?> FinishAsync(InstallRecord record)
    {
        (InstallRecord current, FileHeldException? kept) = await HeldAsync(record);
        await LeftoversAsync(current);
        InstallRecord released = await Releases.ReleaseAsync(current, disk, installFolder, new OutsideUndo(disk, paths, outside), _restored.Add);
        bool saved = !ReferenceEquals(released, current);
        OutsideKept = OutsideChanges.Count(released.Releasing) > 0;
        InstallRecord finished = kept is null && !OutsideKept ? Dropped(released) : released;
        if (kept is null && HeldFiles.HoldsNothing(finished))
        {
            await disk.DeleteRecordAsync(installFolder, CancellationToken.None);
        }
        else if (!ReferenceEquals(finished, saved ? released : record))
        {
            await disk.SaveRecordAsync(installFolder, finished, CancellationToken.None);
        }

        return kept;
    }

    // The held files deleted: the record without those that went, and the first another program kept.
    private async Task<(InstallRecord Current, FileHeldException? Kept)> HeldAsync(InstallRecord record)
    {
        (IReadOnlyList<RecordEntry> left, FileHeldException? kept) = await HeldFiles.DeleteAsync(record, paths, disk, logger);
        _held.AddRange(left.Where(HeldFiles.IsHeld).Select(entry => entry.Path));
        return (left.Count < record.Entries.Count ? record with { Entries = left } : record, kept);
    }

    // What the DLSS 5 install taken back left beside its entries, removed: run again, it finds less.
    private async Task LeftoversAsync(InstallRecord record)
    {
        if (record.Releasing?.Leftovers is { } leftovers)
        {
            await new RuntimeLeftovers(leftovers, record.Game.Executables, paths, installFolder, disk, logger, _removed.Add).RemoveAsync(runtime: true);
        }
    }

    // Nothing of the DLSS 5 install taken back is left: its per-game state goes, and the leftovers that named it, last, so a crash
    // before finds them again.
    private InstallRecord Dropped(InstallRecord record)
    {
        if (record.Releasing?.Leftovers is null)
        {
            return record;
        }

        failures.DropState();
        return record with { Releasing = null };
    }
}
