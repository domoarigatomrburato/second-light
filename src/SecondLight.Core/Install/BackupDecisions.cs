using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The one backup mechanism, decided: what happens to whatever already sits under a backup name before a game's
/// file takes it, and whether a file is the game's original again behind its backup. Read-only.
/// </summary>
/// <param name="paths">The game folder.</param>
/// <param name="prior">The previous install.</param>
/// <param name="logger">Where originals that cannot come back are logged.</param>
internal sealed partial class BackupDecisions(InstallPaths paths, PriorInstall prior, ILogger logger)
{
    private readonly SupersededNames _superseded = new();
    private readonly List<string> _notes = [];

    /// <summary>What the report says about backups: each one superseded.</summary>
    public IReadOnlyList<string> Notes => _notes;

    /// <summary>Where an original that cannot come back is logged.</summary>
    public void OriginalLost(string path) => LogOriginalLost(logger, path);

    /// <summary>
    /// Whether the file at a path <paramref name="before"/> names, whose content is <paramref name="current"/>, is the game's original
    /// again (a launcher verified its files) behind a valid backup: the backup is kept, and nothing is superseded.
    /// </summary>
    /// <exception cref="IOException">The backup cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The backup cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<bool> IsOriginalAgainAsync(Prior? before, FileFacts? current, CancellationToken cancellationToken) =>
        before?.Entry.Original is { } original && original.Facts.Matches(current) && await prior.IsBackupValidAsync(before, cancellationToken);

    /// <summary>The game's file at <paramref name="full"/>, read as <paramref name="original"/>, backed up after its backup name is cleared, and <paramref name="place"/>'s file written in its place.</summary>
    public async Task<IReadOnlyList<InstallAction>> BackUpThenWriteAsync(PlaceFile place, string full, OriginalFile original, Prior? before, CancellationToken cancellationToken) =>
        [.. await ClearBackupNameAsync(full, before, original.Backup, cancellationToken), new BackUpThenWrite(paths.Relative(full), place.Class, place.Facts, place.Source, original)];

    /// <summary>
    /// Before the game's file at <paramref name="full"/> takes its <paramref name="kind"/> backup name: a valid
    /// backup of an older original (the game updated the file since) is superseded, and anything else under the
    /// name is not trusted and is held until commit.
    /// </summary>
    public async Task<IReadOnlyList<InstallAction>> ClearBackupNameAsync(string full, Prior? before, BackupKind kind, CancellationToken cancellationToken)
    {
        List<InstallAction> actions = [];
        BackupKind? superseded = null;
        if (await prior.IsBackupValidAsync(before, cancellationToken))
        {
            superseded = before!.Entry.Original!.Backup;
            actions.Add(Supersede(full, before.Entry.Original));
        }

        string backup = RecordPaths.BackupOf(full, kind);
        if (superseded != kind && File.Exists(backup))
        {
            actions.Add(HoldFile.Untrusted(paths.Relative(backup)));
        }

        return actions;
    }

    /// <summary>The valid backup of an older original behind <paramref name="full"/> moved to the next free superseded name, said in the notes.</summary>
    public RestoreOriginal Supersede(string full, OriginalFile original)
    {
        SupersededName name = _superseded.Pick(full, paths.Relative(full));
        _notes.Add(name.Note);
        return new(paths.Relative(full), original, name.Number);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The game's original behind {Path} cannot be put back: its backup is missing or changed")]
    private static partial void LogOriginalLost(ILogger logger, string path);
}
