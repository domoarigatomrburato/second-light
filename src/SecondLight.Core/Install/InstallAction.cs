using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>
/// One concrete change at one path, as <see cref="InstallResolver"/> decided it from the plan, the disk and
/// the record: the entries it journals before its group runs, and the changes on disk it makes, in order.
/// The transaction makes exactly these changes; the preview shows them.
/// </summary>
/// <param name="Path">The path, relative to the game folder, <c>/</c> separated.</param>
internal abstract record InstallAction(string Path)
{
    /// <summary>The layer of the plan it resolves: the layer of every entry it journals but a held file's, which keeps its own.</summary>
    public RecordLayer Layer { get; init; }

    /// <summary>The entries the record gains, as <see cref="EntryState.Pending"/>, <see cref="EntryState.Held"/> or <see cref="EntryState.Restored"/>, before the group's first change.</summary>
    public abstract IEnumerable<RecordEntry> Journal { get; }

    /// <summary>The changes on disk, in the order they are made.</summary>
    public abstract IReadOnlyList<DiskChange> Changes(InstallPaths paths);

    /// <summary>The shared layer registrations the record gains, before the group's first change.</summary>
    public virtual IEnumerable<LayerRegistration> Registrations => [];

    /// <summary>The graphics preference values the record gains, before the group's first change.</summary>
    public virtual IEnumerable<GraphicsPreferenceEdit> Preferences => [];

    /// <summary>The config edits the record gains, before the group's first change.</summary>
    public virtual IEnumerable<ConfigEdit> ConfigEdits => [];

    /// <summary>
    /// The record once <paramref name="failure"/> of one of this action's changes is accounted for, when it does not stop
    /// the install (a graphics preference Windows refused); null when it stops it, which is every failure by default.
    /// </summary>
    public virtual InstallRecord? Tolerate(InstallRecord record, Exception failure) => null;

    /// <summary>Which of the preview's lists name the action's path: every kind says it, so a new kind cannot be left out of the preview.</summary>
    public abstract PreviewLists Preview { get; }

    /// <summary>
    /// What the action changes outside the game folder (a registration, a Windows setting, a config file), as the
    /// preview's <c>outside:</c> line says it, with its scope and how it is undone; null for an action that stays inside it.
    /// </summary>
    public virtual RouteMessage? Outside => null;

    /// <summary>What the preview says the action does to another layer's file (a DLSS update's build taken over); null for none.</summary>
    public virtual string? PreviewNote => null;
}

/// <summary>The preview's lists of files an action can be in.</summary>
[Flags]
internal enum PreviewLists
{
    /// <summary>In none: a folder made, a change outside the folder.</summary>
    None = 0,

    /// <summary>Files written, created or overwritten.</summary>
    Written = 1,

    /// <summary>Files of the game's or the person's kept under a backup name.</summary>
    BackedUp = 2,

    /// <summary>Things taken out of the way first: the previous install's files, other routes' add-ons, the sidelined compiler.</summary>
    CleanedUp = 4,

    /// <summary>Its path is a pattern only a download resolves.</summary>
    Pattern = 8,
}

/// <summary>
/// Files a download reveals, not yet known (the archive is not in the cache): the preview shows them as a pattern.
/// It changes nothing: a plan holding one is a preview's, never a transaction's.
/// </summary>
/// <param name="Path">The folder they go into and their names' pattern (<c>reshade-shaders/Shaders/lumenite_*.fxh</c>).</param>
internal sealed record WritePattern(string Path) : InstallAction(Path)
{
    public override IEnumerable<RecordEntry> Journal => [];

    public override PreviewLists Preview => PreviewLists.Written | PreviewLists.Pattern;

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [];
}

/// <summary>A file written where nothing is.</summary>
/// <param name="Path">Where.</param>
/// <param name="Class">Whether it stays as written.</param>
/// <param name="Facts">Its hash and size.</param>
/// <param name="Source">Its bytes.</param>
/// <param name="Carried">The game's original the previous install kept in a backup behind this path, which stays; null when none.</param>
internal sealed record WriteNew(string Path, EntryClass Class, FileFacts Facts, FileSource Source, OriginalFile? Carried) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.Written;

    public override IEnumerable<RecordEntry> Journal => [new(Path, Class, EntryState.Pending, Facts, Carried) { Layer = Layer }];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [new WriteFile(paths.Full(Path), Facts, Source)];
}

/// <summary>
/// Our file of the previous install, held beside itself until commit, and the new one written in its place;
/// the game's original behind it, when there is one, keeps its backup.
/// </summary>
/// <param name="Path">Where.</param>
/// <param name="Class">Whether the new file stays as written.</param>
/// <param name="Facts">The new file's hash and size.</param>
/// <param name="Source">The new file's bytes.</param>
/// <param name="Previous">The previous install's entry for the path, relative to this install's game folder.</param>
internal sealed record ReplaceOurs(string Path, EntryClass Class, FileFacts Facts, FileSource Source, RecordEntry Previous) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.Written;

    /// <summary>
    /// The DLSS update's build a route plan takes over at the path (install.md, "Layers"), by its version or file name: it goes at
    /// commit, and the original stays the game's own; null when the previous entry is the plan's own layer.
    /// </summary>
    public string? TakesOver { get; init; }

    /// <summary>
    /// What a plan of <paramref name="layer"/> placing over <paramref name="previous"/>'s file at <paramref name="full"/> takes
    /// over: the DLSS update's build, by its version or its file name when it carries none; null for the plan's own layer.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<string?> TakesOverAsync(RecordEntry previous, RecordLayer layer, string full, CancellationToken cancellationToken)
    {
        if (previous.Layer == layer || previous.Layer != RecordLayer.DlssUpdate)
        {
            return null;
        }

        string version;
        try
        {
            version = await Executables.Executable.FileVersionAsync(full, cancellationToken);
        }
        catch (IOException)
        {
            version = "";
        }

        return version.Length > 0 ? version : System.IO.Path.GetFileName(full);
    }

    public override string? PreviewNote => TakesOver is { } build ? Texts.Format("PreviewTakesOver", System.IO.Path.GetFileName(Path), build) : null;

    public override IEnumerable<RecordEntry> Journal =>
    [
        Previous with { State = EntryState.Held, Original = null },
        new(Path, Class, EntryState.Pending, Facts, Previous.Original) { Layer = Layer },
    ];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths)
    {
        string full = paths.Full(Path);
        return [new MoveFile(full, InstallPaths.HeldOf(full)), new WriteFile(full, Facts, Source)];
    }
}

/// <summary>The game's own file renamed to its backup name, then ours written in its place.</summary>
/// <param name="Path">Where.</param>
/// <param name="Class">Whether our file stays as written.</param>
/// <param name="Facts">Our file's hash and size.</param>
/// <param name="Source">Our file's bytes.</param>
/// <param name="Original">The game's file, as read before any change.</param>
internal sealed record BackUpThenWrite(string Path, EntryClass Class, FileFacts Facts, FileSource Source, OriginalFile Original) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.Written | PreviewLists.BackedUp;

    public override IEnumerable<RecordEntry> Journal => [new(Path, Class, EntryState.Pending, Facts, Original) { Layer = Layer }];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths)
    {
        string full = paths.Full(Path);
        return [new BackUpFile(full, RecordPaths.BackupOf(full, Original.Backup)), new WriteFile(full, Facts, Source)];
    }
}

/// <summary>A file that is not ours renamed out of the way, under its backup name.</summary>
/// <param name="Path">Where.</param>
/// <param name="Original">The file, as read before any change.</param>
internal sealed record MoveAsideFile(string Path, OriginalFile Original) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.BackedUp | PreviewLists.CleanedUp;

    public override IEnumerable<RecordEntry> Journal => [new(Path, EntryClass.Component, EntryState.Pending, null, Original) { Layer = Layer }];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths)
    {
        string full = paths.Full(Path);
        return [new BackUpFile(full, RecordPaths.BackupOf(full, Original.Backup))];
    }
}

/// <summary>
/// A file held beside itself until commit: our file of the previous install the new one no longer places, or
/// a file under a backup name the record does not vouch for, which the real backup is to take.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Entry">Its held entry.</param>
internal sealed record HoldFile(string Path, RecordEntry Entry) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.CleanedUp;

    public override IEnumerable<RecordEntry> Journal => [Entry];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths)
    {
        string full = paths.Full(Path);
        return [new MoveFile(full, InstallPaths.HeldOf(full))];
    }

    /// <summary>Holds our file of the previous install, whose entry is <paramref name="previous"/>.</summary>
    public static HoldFile Ours(RecordEntry previous) => new(previous.Path, previous with { State = EntryState.Held, Original = null });

    /// <summary>Holds the untrusted file at <paramref name="path"/>, under a backup name.</summary>
    public static HoldFile Untrusted(string path) => new(path, new(path, EntryClass.Component, EntryState.Held, null, null));
}

/// <summary>
/// A game's original the previous install kept, renamed from its backup name: back under its path, when the new
/// install no longer places anything there, or to a superseded name, when the game has replaced the file since.
/// </summary>
/// <param name="Path">The file the original belongs to.</param>
/// <param name="Original">The original, as the previous install recorded it.</param>
/// <param name="Superseded">The superseded name's number it goes to; null when it goes back under the path.</param>
internal sealed record RestoreOriginal(string Path, OriginalFile Original, int? Superseded) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.CleanedUp;

    public override IEnumerable<RecordEntry> Journal => [new(Path, EntryClass.Component, EntryState.Restored, null, Original) { Superseded = Superseded, Layer = Layer }];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths)
    {
        string full = paths.Full(Path);
        string to = Superseded is { } number ? InstallPaths.SupersededOf(full, number) : full;
        return [new MoveFile(RecordPaths.BackupOf(full, Original.Backup), to)];
    }
}

/// <summary>A folder created, recorded so uninstall removes it when empty.</summary>
/// <param name="Path">The folder.</param>
internal sealed record MakeFolder(string Path) : InstallAction(Path)
{
    public override PreviewLists Preview => PreviewLists.None;

    public override IEnumerable<RecordEntry> Journal => [];

    public override IReadOnlyList<DiskChange> Changes(InstallPaths paths) => [new CreateFolderChange(paths.Full(Path))];
}
