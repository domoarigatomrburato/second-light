namespace SecondLight.Core.Records;

/// <summary>
/// Which files are this tool's, by the install record as <see cref="InstallRecords"/> read it: the one
/// home of that question. A missing or unreadable record means nothing is ours: a damaged record is
/// never guessed at.
/// </summary>
internal sealed class OwnedFiles
{
    private readonly string? _gameFolder;
    private readonly Dictionary<string, RecordEntry> _entries = [with(StringComparer.OrdinalIgnoreCase)];

    /// <param name="recorded">The record found by <see cref="InstallRecords"/>, or null: its entries are relative to the game folder it derived.</param>
    public OwnedFiles(RecordedInstall? recorded)
    {
        if (recorded is not { Record: { } record, GameFolder: { } gameFolder })
        {
            return;
        }

        _gameFolder = RecordPaths.Folder(gameFolder);
        // A held file is beside its path and a restored original is the game's: the entry placed at the path answers for it.
        foreach (RecordEntry entry in record.Placed)
        {
            // The reader kept the first of two entries naming one path; so does this.
            _ = _entries.TryAdd(RecordPaths.Key(entry.Path), entry);
        }
    }

    /// <param name="record">A record as a transaction holds it, its entries relative to <paramref name="gameFolder"/>.</param>
    /// <param name="gameFolder">The game folder.</param>
    public OwnedFiles(InstallRecord record, string gameFolder)
        : this(new RecordedInstall(InstallState.Installing, []) { Record = record, GameFolder = gameFolder })
    {
    }

    /// <summary>
    /// Whether the record lists the file at <paramref name="path"/> as written by this tool over nothing
    /// of the game's: the cheap check the graphics decision and the runtime reader make. A file whose
    /// original the record keeps (a swap), or one moved aside, is the game's.
    /// </summary>
    public bool IsListedAsOurs(string path) => Listed(path) is { Original: null };

    /// <summary>Whether the record lists the file at <paramref name="path"/> as one the tool wrote, over the game's own or not.</summary>
    public bool IsListed(string path) => Listed(path) is not null;

    /// <summary>
    /// Whether the file at <paramref name="path"/> is ours, as install decides before it overwrites, moves
    /// or deletes it: listed as written, and for a component its current content hashes to what was
    /// written (a game update may have replaced it). A config file listed is ours whatever its content;
    /// a missing file is not ours.
    /// </summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<bool> IsOursAsync(string path, CancellationToken cancellationToken) => Listed(path) switch
    {
        null => false,
        { Class: EntryClass.Config } => File.Exists(path),

        // The size is compared first: a file of another size is not hashed.
        { Written: { } written } => await written.IsAtAsync(path, cancellationToken),
        _ => false,
    };

    /// <summary>Whether the file at <paramref name="path"/>, whose content is <paramref name="current"/> (null: no file), is ours, as <see cref="IsOursAsync"/> decides.</summary>
    public bool IsOurs(string path, FileFacts? current) =>
        current is not null && Listed(path) is { } entry && (entry.Class == EntryClass.Config || current.Matches(entry.Written));

    /// <summary>Whether <paramref name="entry"/>'s backup is there and holds exactly the recorded original.</summary>
    /// <exception cref="IOException">The backup cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The backup cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<bool> IsBackupValidAsync(RecordEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return BackupOf(entry) is { } backup && await entry.Original!.Facts.IsAtAsync(backup, cancellationToken);
    }

    /// <summary>
    /// The placed entries, one per path, each with its full path: of two entries naming one path, the first, as the reader keeps it.
    /// None without a record.
    /// </summary>
    public IEnumerable<(string Full, RecordEntry Entry)> Entries => _gameFolder is { } folder ? _entries.Values.Select(entry => (RecordPaths.Full(folder, entry.Path), entry)) : [];

    /// <summary>The placed entry naming the file at <paramref name="path"/>, moved aside or not; null when none does.</summary>
    public RecordEntry? EntryAt(string path) =>
        _gameFolder is not null && RecordPaths.KeyBelow(_gameFolder, path) is { } key ? _entries.GetValueOrDefault(key) : null;

    /// <summary>Whether the file at <paramref name="path"/> (a superseded backup, say) is there and holds exactly <paramref name="entry"/>'s recorded original.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<bool> IsOriginalAsync(RecordEntry entry, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Original is { } original && await original.Facts.IsAtAsync(path, cancellationToken);
    }

    /// <summary>
    /// The path of the first of <paramref name="entries"/> whose backup is there and is not the recorded original, beside a file
    /// that is not the original either; null when there is none.
    /// </summary>
    /// <exception cref="IOException">A file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<string?> ChangedBackupAsync(IEnumerable<RecordEntry> entries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        foreach (RecordEntry entry in entries)
        {
            if (BackupOf(entry) is { } backup
                && File.Exists(backup)
                && !await IsBackupValidAsync(entry, cancellationToken)
                && !await IsOriginalAsync(entry, RecordPaths.Full(_gameFolder!, entry.Path), cancellationToken))
            {
                return entry.Path;
            }
        }

        return null;
    }

    // The backup's name is derived from the entry's path, never read from the record.
    private string? BackupOf(RecordEntry entry) =>
        _gameFolder is not null && entry.Original is { } original ? RecordPaths.BackupOf(RecordPaths.Full(_gameFolder, entry.Path), original.Backup) : null;

    // An entry moved aside holds nothing of ours under its path.
    private RecordEntry? Listed(string path) => EntryAt(path) is { State: not EntryState.MovedAside } entry ? entry : null;
}
