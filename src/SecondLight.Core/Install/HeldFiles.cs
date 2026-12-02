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
    /// Whether the committed <paramref name="record"/> holds nothing once its held files go: no other entry, no replay, no change
    /// outside its files, no release to finish and no folder it created. It is deleted, as the commit of the last layer taken back
    /// leaves it.
    /// </summary>
    public static bool HoldsNothing(InstallRecord record) => record.Entries.All(IsHeld) && !InstallReplay.HoldsDlss5Parts(record);

    /// <summary>
    /// Deletes every held file of the committed <paramref name="record"/>; a file another program holds keeps its entry. Never
    /// cancelled: the install has committed.
    /// </summary>
    /// <returns>The entries left, and the first held file another program kept, with the error Windows gave; null when every one went.</returns>
    public static async Task<(IReadOnlyList<RecordEntry> Left, FileHeldException? Kept)> DeleteAsync(InstallRecord record, InstallPaths paths, InstallDisk disk, ILogger logger)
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

        return (left, first);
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
