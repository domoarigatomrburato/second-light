using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// An install plan made concrete against the disk and the record, by <see cref="InstallResolver"/>: the
/// record the journal opens with, and per group the actions it takes. The transaction executes exactly
/// this; the preview reads it.
/// </summary>
/// <param name="Paths">The game folder's places.</param>
/// <param name="InstallFolder">The install folder, full: where the record is.</param>
/// <param name="Opening">
/// The record saved before the first change: state <see cref="RecordState.Installing"/>, the previous
/// install's entries carried over, and the previous record whole when there is one.
/// </param>
/// <param name="Groups">The groups, in order: the previous install's files set aside first, when any, then the plan's.</param>
internal sealed record ResolvedInstall(InstallPaths Paths, string InstallFolder, InstallRecord Opening, IReadOnlyList<ResolvedGroup> Groups)
{
    /// <summary>What the plan is.</summary>
    public PlanKind Kind { get; init; } = PlanKind.Route;

    /// <summary>What the install says, for the report: the opening record's notes for a route plan, its own for a DLSS update's.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>The install's warnings, for the preview: the opening record's for a route plan, its own for a DLSS update's.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>What became of each previous entry of the plan's layer it releases, as the uninstall would say it.</summary>
    public IReadOnlyList<Undone> Released { get; init; } = [];

    /// <summary>
    /// <paramref name="committed"/> as it is saved: the originals put back are the game's again, so nothing of them stays; the
    /// <paramref name="quarantined"/> warning is the DLSS 5 install's, and a DLSS update only says it.
    /// </summary>
    public InstallRecord Committed(InstallRecord committed, IReadOnlyList<string> quarantined) => committed with
    {
        Warnings = !Kind.KeepsRecordParts ? [.. committed.Warnings, .. quarantined] : committed.Warnings,
        Entries = [.. committed.Entries.Where(entry => entry.State != EntryState.Restored)],
    };

    /// <summary>
    /// What the install committed as <paramref name="record"/> says, what it released, and what its commit's tail <paramref name="told"/>:
    /// a route plan's warnings are its record's, which a step it tolerated added to; a DLSS update's its own.
    /// </summary>
    public InstallCommitted Outcome(InstallRecord record, IReadOnlyList<string> quarantined, CommitTail told) =>
        new(Notes, !Kind.KeepsRecordParts ? record.Warnings : [.. Warnings, .. quarantined])
        {
            FilesWritten = record.Entries.Count(entry => entry.State == EntryState.Written),
            Record = record,
            Released = Released,
            Tail = told,
        };

    /// <summary>The steps of progress: the journal, one per group, the check and the commit.</summary>
    public int ProgressSteps => Groups.Count + 3;

    /// <summary>Every group's actions, in order.</summary>
    public IEnumerable<InstallAction> Actions => Groups.SelectMany(group => group.Actions);

    /// <summary>Every action's changes on disk, in order.</summary>
    public IEnumerable<DiskChange> Changes => Actions.SelectMany(action => action.Changes(Paths));

    /// <summary>The entries this install journals, in order.</summary>
    public IEnumerable<RecordEntry> Journaled => Actions.SelectMany(action => action.Journal);

    /// <summary>
    /// Every change on disk the transaction makes when nothing fails, in order: the record's saves, each
    /// group's changes between the saves that journal them, and the commit, which deletes the held files.
    /// </summary>
    public IReadOnlyList<WriteStep> Steps()
    {
        WriteStep save = new(WriteKind.SaveRecord, InstallRecords.PathOf(InstallFolder));
        List<WriteStep> steps = [save];
        foreach (ResolvedGroup group in Groups.Where(group => group.Actions.Count > 0))
        {
            steps.Add(save);
            steps.AddRange(group.Actions.SelectMany(action => action.Changes(Paths)).SelectMany(change => change.Steps(IsReadOnlyWhenChanged)));
            steps.Add(save);
        }

        steps.Add(save);
        DeleteFile[] held = [.. Journaled.Where(HeldFiles.IsHeld).Select(entry => HeldFiles.DeleteOf(entry, Paths))];
        if (held.Length > 0)
        {
            steps.AddRange(held.SelectMany(change => change.Steps(IsReadOnlyWhenChanged)));
            steps.Add(save);
        }

        return steps;
    }

    // A held file is not there yet: the file it will hold is, with the attributes a rename keeps.
    private static bool IsReadOnlyWhenChanged(string path)
    {
        string now = !File.Exists(path) && path.EndsWith(RecordNames.HeldSuffix, StringComparison.Ordinal) ? path[..^RecordNames.HeldSuffix.Length] : path;
        return File.Exists(now) && File.GetAttributes(now).HasFlag(FileAttributes.ReadOnly);
    }
}

/// <summary>One group made concrete.</summary>
/// <param name="Name">The step's name, as progress shows it.</param>
/// <param name="Actions">The actions, in order; none when everything the group wants is already so.</param>
internal sealed record ResolvedGroup(string Name, IReadOnlyList<InstallAction> Actions)
{
    /// <summary><paramref name="actions"/>, each the action of a plan of <paramref name="layer"/>: as they are for the DLSS 5 install's, the default.</summary>
    public static IReadOnlyList<InstallAction> Layered(IReadOnlyList<InstallAction> actions, RecordLayer layer) =>
        actions.All(action => action.Layer == layer) ? actions : [.. actions.Select(action => action with { Layer = layer })];

    /// <summary><paramref name="record"/> with what this group's actions journal added: entries, created folders, config edits, registrations and graphics preferences.</summary>
    public InstallRecord JournaledOnto(InstallRecord record) => record with
    {
        Entries = [.. record.Entries, .. Actions.SelectMany(action => action.Journal)],
        ConfigEdits = [.. record.ConfigEdits, .. Actions.SelectMany(action => action.ConfigEdits)],
        CreatedFolders = [.. record.CreatedFolders, .. Actions.OfType<MakeFolder>().Select(folder => folder.Path)],
        Registrations = [.. record.Registrations, .. Actions.SelectMany(action => action.Registrations)],
        GraphicsPreferences = [.. record.GraphicsPreferences, .. Actions.SelectMany(action => action.Preferences)],
    };
}
