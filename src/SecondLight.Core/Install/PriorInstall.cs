using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The install a transaction runs over (an update, a reinstall, a route switch) or a rollback returns to, as
/// the transaction's game folder names it: the one place its record is rebased, its placed entries indexed by
/// full path and its created folders listed, and which of its files and backups are still ours.
/// </summary>
internal sealed class PriorInstall
{
    private readonly OwnedFiles _owned;
    private readonly InstallPaths? _folder;
    private readonly InstallPaths _paths;
    // Each placed entry inside the game folder by the entry OwnedFiles answers for its path: its full path, and itself rebased.
    private readonly Dictionary<RecordEntry, KeyValuePair<string, Prior>> _entries = [with(ReferenceEqualityComparer.Instance)];

    private PriorInstall(InstallRecord? record, string? folder, InstallPaths paths, ILogger logger)
    {
        _paths = paths;
        if (record is null || folder is null)
        {
            _owned = new(null);
            return;
        }

        Record = record;
        _folder = new(folder);
        _owned = new(record, folder);
        Index(paths, logger);

        CreatedFolders = new HashSet<string>(record.CreatedFolders.Select(_folder.Full), StringComparer.OrdinalIgnoreCase);
        ConfigEdits = [.. record.ConfigEdits.Select(edit => edit.Moved(Rebased(edit.File)))];
        ReleasingEdits = [.. record.Releasing?.ConfigEdits.Select(edit => edit.Moved(Rebased(edit.File))) ?? []];
    }

    /// <summary>The previous record, whole; null on a fresh install.</summary>
    public InstallRecord? Record { get; }

    /// <summary>
    /// The previous install's replay, typed: its route, settings and game facts; null on a fresh install, and when its record's
    /// replay is unknown (an install over it is refused).
    /// </summary>
    public InstallReplay? Replay => field ??= Record is { } record ? InstallReplay.Read(record).Known : null;

    /// <summary>Each component's id and version as the previous install's record lists them; empty on a fresh install.</summary>
    public IReadOnlyDictionary<string, string> Components => Record?.Components ?? new Dictionary<string, string>();

    /// <summary>Every placed entry inside the game folder, by full path; of two naming one path, the first (<see cref="OwnedFiles.Entries"/>).</summary>
    public IEnumerable<KeyValuePair<string, Prior>> Entries => _entries.Values;

    /// <summary>The paths, relative to the game folder, the record lists, or only those it keeps moved aside.</summary>
    public IReadOnlySet<string> Keys(bool movedAsideOnly) =>
        new HashSet<string>(Entries.Select(entry => entry.Value.Entry).Where(entry => !movedAsideOnly || entry.State == EntryState.MovedAside).Select(entry => RecordPaths.Key(entry.Path)), StringComparer.OrdinalIgnoreCase);

    /// <summary>The previous install's config edits, their files relative to the new install's game folder.</summary>
    public IReadOnlyList<ConfigEdit> ConfigEdits { get; } = [];

    /// <summary>The config edits the previous install still had to release, their files relative to the new install's game folder.</summary>
    public IReadOnlyList<ConfigEdit> ReleasingEdits { get; } = [];

    /// <summary>The folders the previous install created, full.</summary>
    public IReadOnlySet<string> CreatedFolders { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The install a transaction over <paramref name="recorded"/> runs over: only an <see cref="InstallState.Installed"/> record is one.</summary>
    public static PriorInstall Of(RecordedInstall? recorded, InstallPaths paths, ILogger logger) =>
        recorded is { State: InstallState.Installed, Record: { } record, GameFolder: { } folder }
            ? new(record, folder, paths, logger)
            : new(null, null, paths, logger);

    /// <summary>The install the open <paramref name="record"/> in <paramref name="installFolder"/> was made over, which its rollback returns to.</summary>
    public static PriorInstall Before(InstallRecord record, string installFolder, InstallPaths paths, ILogger logger) =>
        record.Previous is { } previous && RecordPaths.GameFolderOf(installFolder, previous.InstallFolder) is { } folder
            ? new(previous, folder, paths, logger)
            : new(null, null, paths, logger);

    /// <summary>The entry naming <paramref name="full"/>; null when none does.</summary>
    public Prior? At(string full) => _owned.EntryAt(full) is { } entry && _entries.TryGetValue(entry, out KeyValuePair<string, Prior> at) ? at.Value : null;

    /// <summary>
    /// The record an install's journal opens with: state <see cref="RecordState.Installing"/>, <paramref name="header"/>'s
    /// parts, <paramref name="carried"/> as its first entries (its config edits, registrations and graphics preferences only as the
    /// plan carries or journals them again), with the previous record whole.
    /// </summary>
    public InstallRecord Opening(PlanHeader header, string installFolder, IReadOnlyList<RecordEntry> carried) => header.Replay.Onto(new(
        InstallRecords.Format,
        header.ToolVersion,
        RecordState.Installing,
        installFolder,
        new RecordedGame(header.Executables),
        header.Components,
        carried,
        // Config edits, registrations and graphics preferences are the plan's to journal again; the rest are released at commit.
        [],
        [],
        [],
        [.. CreatedFolders.Select(_paths.Relative)],
        header.Notes,
        header.Warnings,
        header.Skipped)
    {
        Previous = Record,
    });

    /// <summary>Whether the file at <paramref name="full"/>, whose content is <paramref name="current"/>, is ours by <paramref name="prior"/>: written by the previous install and unchanged since.</summary>
    public bool IsOurs(Prior? prior, string full, FileFacts? current) =>
        prior is { Entry.State: not EntryState.MovedAside } && _owned.IsOurs(full, current);

    /// <summary>
    /// Whether the file at <paramref name="full"/> is ours by <paramref name="prior"/>, read only as far as needed: listed as written
    /// by the previous install, then its size, then its hash (<see cref="OwnedFiles.IsOursAsync"/>).
    /// </summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<bool> IsOursAsync(Prior? prior, string full, CancellationToken cancellationToken) =>
        prior is { Entry.State: not EntryState.MovedAside } && await _owned.IsOursAsync(full, cancellationToken);

    /// <summary>Whether <paramref name="prior"/> keeps an original whose backup holds exactly the recorded bytes.</summary>
    public async Task<bool> IsBackupValidAsync(Prior? prior, CancellationToken cancellationToken) =>
        prior is { Entry.Original: not null } && await _owned.IsBackupValidAsync(prior.Recorded, cancellationToken);

    /// <summary><paramref name="edit"/>, relative to the new install's game folder, as the previous install's game folder names it.</summary>
    public ConfigEdit Back(ConfigEdit edit) => _folder is null ? edit : edit.Moved(_folder.Relative(_paths.Full(edit.File)));

    // Once: each entry rebased to the new install's game folder, spelled as recorded; one outside it is logged and left out.
    private void Index(InstallPaths paths, ILogger logger)
    {
        foreach ((string full, RecordEntry entry) in _owned.Entries)
        {
            if (paths.Contains(full))
            {
                _entries[entry] = KeyValuePair.Create(full, new Prior(entry with { Path = Rebased(entry.Path) }, entry));
            }
            else
            {
                InstallResolver.LogOutside(logger, entry.Path);
            }
        }
    }

    private string Rebased(string relative) => _paths.Relative(_folder!.Full(relative));
}

/// <summary>One entry of the previous install: as the new install's game folder names it, and as its own record does.</summary>
/// <param name="Entry">Relative to the new install's game folder.</param>
/// <param name="Recorded">As recorded.</param>
internal sealed record Prior(RecordEntry Entry, RecordEntry Recorded);
