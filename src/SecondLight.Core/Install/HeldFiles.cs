using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>The files held until commit: deleted once it commits.</summary>
internal static partial class HeldFiles
{
    /// <summary>Whether <paramref name="entry"/> is a held file's.</summary>
    public static bool IsHeld(RecordEntry entry) => entry.State == EntryState.Held;

    /// <summary>The commit's change for the held <paramref name="entry"/>: its held file deleted.</summary>
    public static DeleteFile DeleteOf(RecordEntry entry, InstallPaths paths) => new(InstallPaths.HeldOf(paths.Full(entry.Path)));

    /// <summary>
    /// The tail of a commit, live or finished after a crash: what the committed <paramref name="record"/> releases released through
    /// <paramref name="outside"/> (each graphics preference put back added to <paramref name="restored"/>), then its held files
    /// deleted, then the record itself when nothing is left on it (a layer taken back, the last). Never cancelled: the install has
    /// committed.
    /// </summary>
    /// <returns>The first held file another program kept, with the error Windows gave; null when every one went.</returns>
    /// <exception cref="IOException">The record could not be saved, or a change failed other than by a held file.</exception>
    public static async Task<FileHeldException?> FinishCommitAsync(InstallRecord record, InstallPaths paths, InstallDisk disk, string installFolder, IOutsideChanges outside, ILogger logger, ICollection<GraphicsPreferenceEdit>? restored = null)
    {
        record = await Releases.ReleaseAsync(record, disk, installFolder, new OutsideUndo(disk, paths, outside), restored is null ? null : restored.Add);
        FileHeldException? kept = record.Entries.Any(IsHeld) ? await DeleteAsync(record, paths, disk, installFolder, logger) : null;
        if (kept is null && HoldsNothing(record with { Entries = [.. record.Entries.Where(entry => !IsHeld(entry))] }))
        {
            await disk.DeleteRecordAsync(installFolder, CancellationToken.None);
        }

        return kept;
    }

    /// <summary>
    /// Whether the committed <paramref name="record"/> holds nothing: no entry, no change outside its files, and no DLSS 5 install.
    /// It is deleted, as the commit of the last layer taken back leaves it.
    /// </summary>
    public static bool HoldsNothing(InstallRecord record) => record.Entries.Count == 0 && !OutsideChanges.Carries(record) && InstallReplay.Read(record).None;

    /// <summary>
    /// Deletes every held file of the committed <paramref name="record"/> and saves it without their entries;
    /// a file another program holds keeps its entry. Never cancelled: the install has committed.
    /// </summary>
    /// <returns>The first held file another program kept, with the error Windows gave; null when every one went.</returns>
    public static async Task<FileHeldException?> DeleteAsync(InstallRecord record, InstallPaths paths, InstallDisk disk, string installFolder, ILogger logger)
    {
        List<RecordEntry> left = [];
        FileHeldException? first = null;
        foreach (RecordEntry entry in record.Entries)
        {
            FileHeldException? kept = IsHeld(entry) ? await TryDeleteAsync(disk, DeleteOf(entry, paths), logger) : null;
            if (!IsHeld(entry) || kept is not null)
            {
                left.Add(entry);
            }

            first ??= kept;
        }

        await disk.SaveRecordAsync(installFolder, record with { Entries = left }, CancellationToken.None);
        return first;
    }

    // Gone already (a commit finished half way) is deleted.
    private static async Task<FileHeldException?> TryDeleteAsync(InstallDisk disk, DeleteFile delete, ILogger logger)
    {
        try
        {
            if (File.Exists(delete.Path))
            {
                await disk.RunAsync(delete, CancellationToken.None);
            }

            return null;
        }
        catch (FileHeldException held)
        {
            LogHeldLeft(logger, delete.Path);
            return held;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The held file {Path} could not be deleted; the next install of the folder deletes it")]
    private static partial void LogHeldLeft(ILogger logger, string path);
}
