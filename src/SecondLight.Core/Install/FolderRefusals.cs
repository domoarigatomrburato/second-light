using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// The refusals the folder decides, from read-only queries only: whether it is there and writable, whether the
/// game runs from it, whether a file the install changes is held, and whether its drive has the room.
/// </summary>
internal static class FolderRefusals
{
    /// <summary>
    /// Room the install record takes beside the bytes the install writes: its largest size, once more for the
    /// temporary file each atomic save writes beside it.
    /// </summary>
    private const long RecordMargin = 2L * InstallRecords.MaxBytes;

    /// <summary>
    /// Why the install folder cannot be written: missing, or not writable by the current user, worded for a store
    /// folder the Xbox app owns; null when it can. Asked of the folder, never by writing a probe.
    /// </summary>
    public static InstallBlocker? Access(IFolderAccess access, GameEntry game, string installFolder) => access.CanWrite(installFolder) switch
    {
        FolderAccess.Writable => null,
        FolderAccess.Missing => new(BlockerKind.FolderMissing, Texts.Format("RefusalFolderMissing", installFolder)),
        _ when game.InLockedStoreFolder => new(BlockerKind.StoreFolder, Texts.Format("RefusalStoreFolder", installFolder)),
        _ => new(BlockerKind.FolderDenied, Texts.Format("RefusalFolderDenied", installFolder)),
    };

    /// <summary>
    /// Why the install cannot go ahead while a program from <paramref name="gameFolder"/> or <paramref name="installFolder"/>
    /// runs: its files are open, in install's words naming the program, whose path it carries. Asked before anything is gathered
    /// and again just before the transaction.
    /// </summary>
    public static InstallBlocker? GameRunning(IProcesses processes, string gameFolder, string installFolder) =>
        RunningGames.Of(processes, gameFolder, installFolder) is { ImagePath: { } image }
            ? new(BlockerKind.GameRunning, Texts.Format("RefusalGameRunning", Path.GetFileName(image))) { Program = image }
            : null;

    /// <summary>The refusal of a file the install must read first and cannot, saying what <paramref name="failure"/> said.</summary>
    public static InstallBlocker Unreadable(Exception failure) => new(BlockerKind.Unreadable, Texts.Format("RefusalUnreadable", failure.Message));

    /// <summary>
    /// The files <paramref name="resolved"/> overwrites, renames or deletes that another program holds now, each named: relative
    /// to the game folder, or in full for a layer file outside it.
    /// </summary>
    public static IEnumerable<InstallBlocker> Locked(ResolvedInstall resolved) =>
        FileLocks.Held(Touched(resolved))
            .Select(held => new InstallBlocker(BlockerKind.Locked, Texts.Format("RefusalLocked", resolved.Paths.Relative(held.Path) is { Length: > 0 } relative ? relative : held.Path)));

    /// <summary>
    /// Why a drive cannot take <paramref name="resolved"/>, one refusal per drive short of room: the game's takes every byte
    /// written in the game folder plus the record's margin, and each layer file counts on its own drive. A file is written to
    /// a temporary name beside its own and renamed, so its bytes are counted once; backups are renames and cost nothing.
    /// None when there is room, or when a drive's free space is not known.
    /// </summary>
    public static IEnumerable<InstallBlocker> FreeSpace(IFreeSpace space, ResolvedInstall resolved)
    {
        long game = RecordMargin + resolved.Changes.OfType<WriteFile>().Sum(write => write.Facts.Size);
        IEnumerable<(DriveSpace Drive, long Bytes)> needs = [
            (space.DriveOf(resolved.Paths.GameFolder), game),
            .. resolved.Changes.OfType<WriteLayerFile>().Select(layer => (space.DriveOf(layer.Path), layer.Facts.Size)),
        ];
        return needs
            .GroupBy(need => need.Drive.Name, StringComparer.OrdinalIgnoreCase)
            .Select(drive => Short(drive.First().Drive, drive.Sum(need => need.Bytes)))
            .OfType<InstallBlocker>();
    }

    // The refusal of a drive with less room than needed; null when it has the room or its free space is not known.
    private static InstallBlocker? Short(DriveSpace drive, long needed) =>
        drive.FreeBytes is { } free && free < needed
            ? new(BlockerKind.FreeSpace, Texts.Format("RefusalFreeSpace", drive.Name, ByteSizes.HumanSize(free), ByteSizes.HumanSize(needed)))
            : null;

    // The existing files the install renames away or deletes: every file it overwrites is renamed first (backed up or held).
    private static IEnumerable<string> Touched(ResolvedInstall resolved) =>
        resolved.Changes
            .SelectMany(change => change.Steps(_ => false))
            .Where(step => step.Kind is WriteKind.Move or WriteKind.Replace or WriteKind.Delete)
            .Select(step => step.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase);
}
