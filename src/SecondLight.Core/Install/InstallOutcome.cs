using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install;

/// <summary>How an install ended: committed, failed (and rolled back as far as it could), or refused before writing.</summary>
public abstract record InstallOutcome
{
    private protected InstallOutcome()
    {
    }

    /// <summary>Whether the folder held a transaction an earlier run left open, which this one finished first.</summary>
    public bool Recovered { get; init; }
}

/// <summary>The install committed.</summary>
/// <param name="Notes">What the install says, for the report.</param>
/// <param name="Warnings">Its warnings, the files that vanished after being written included.</param>
public sealed record InstallCommitted(IReadOnlyList<string> Notes, IReadOnlyList<string> Warnings) : InstallOutcome
{
    /// <summary>How many files the install wrote, as its committed record lists them.</summary>
    public int FilesWritten { get; init; }

    /// <summary>What became of each previous entry of its layer the install no longer names, as the uninstall says it.</summary>
    internal IReadOnlyList<Undone> Released { get; init; } = [];

    /// <summary>The record the commit saved, before its tail deleted the held files and released what it releases.</summary>
    internal InstallRecord? Record { get; init; }

    /// <summary>What the commit's tail did and left: the graphics preferences put back, the logs removed, the held files and changes outside the files kept.</summary>
    internal CommitTail? Tail { get; init; }
}

/// <summary>The install stopped; what it had done was taken back out as far as it could be.</summary>
public sealed record InstallFailed : InstallOutcome
{
    /// <param name="note">The failure note kept for the folder.</param>
    /// <param name="opening">The result card's opening sentence: what became of the folder.</param>
    /// <param name="cause">The cause the note's text gives after <paramref name="opening"/>.</param>
    internal InstallFailed(FailureNote note, string opening, NoteCause cause)
    {
        Note = note;
        Opening = opening;
        Cause = cause;
    }

    /// <summary>The failure note kept for the folder.</summary>
    public FailureNote Note { get; }

    /// <summary>The result card's opening sentence: what became of the folder.</summary>
    public string Opening { get; }

    /// <summary>The cause the note's text gives after <see cref="Opening"/>: its kind, detail and paragraph.</summary>
    internal NoteCause Cause { get; }
}

/// <summary>The install was refused before anything was written.</summary>
/// <param name="Reason">Why.</param>
public sealed record InstallRefused(InstallRefusal Reason) : InstallOutcome
{
    /// <summary>Why the folder's record cannot be read, when that is the reason.</summary>
    public RecordProblem? Problem { get; init; }

    /// <summary>For <see cref="InstallRefusal.BackupChanged"/>, the file whose backup is not the one recorded, relative to the game folder.</summary>
    internal string? Path { get; init; }

    /// <summary>Whether the folder's record is what refuses it, rather than the plan: unreadable, elsewhere, or set up with a route this version no longer knows.</summary>
    internal bool ByRecord => Reason is InstallRefusal.RecordUnreadable or InstallRefusal.RecordOutsideGameFolder or InstallRefusal.ReplayUnknown;

    /// <summary>The refusal in words, ending with what to do.</summary>
    public string Text => Reason == InstallRefusal.BackupChanged ? Texts.Format("UninstallRefusedBackupChanged", Path) : Texts.Text(Reason switch
    {
        InstallRefusal.RecordUnreadable => "RefusalRecordUnreadable",
        InstallRefusal.RecordOutsideGameFolder => "RefusalRecordElsewhere",
        InstallRefusal.ReplayUnknown => "RefusalReplayUnknown",
        InstallRefusal.SharedPlacesMissing => "RefusalSharedPlaces",
        InstallRefusal.RemovalUnfinished => "RefusalRemovalUnfinished",
        _ => "RefusalPlan",
    });
}

/// <summary>Why an install was refused before writing.</summary>
public enum InstallRefusal
{
    /// <summary>The folder's record is damaged, the wrong shape, newer than this build, or cannot be read now.</summary>
    RecordUnreadable,

    /// <summary>The folder's record names a game folder outside the one being installed into.</summary>
    RecordOutsideGameFolder,

    /// <summary>
    /// The folder's record reads, but was set up with a route or settings this version no longer knows: uninstall first, then
    /// install. Its uninstall is exact.
    /// </summary>
    ReplayUnknown,

    /// <summary>The install would touch a place outside the game folder, by its spelling or through a link.</summary>
    PathOutsideGameFolder,

    /// <summary>The install names one path twice, or keeps an entry the previous install does not list.</summary>
    PlanConflict,

    /// <summary>An uninstall left part way could not be finished (the game runs, or something is left): finish the uninstall first.</summary>
    RemovalUnfinished,

    /// <summary>The install registers a layer or sets the graphics preference, and has no registry or layer folder to do it with.</summary>
    SharedPlacesMissing,

    /// <summary>
    /// A layer's taking back would put back a backup that is not the file recorded, beside a file that is not the game's original
    /// again: refused before anything was written.
    /// </summary>
    BackupChanged,
}

/// <summary>Where an install stands, for its progress: step <paramref name="Step"/> of <paramref name="Count"/>, counted from 1.</summary>
/// <param name="Step">The step starting.</param>
/// <param name="Count">The steps in all: one per group, plus the journal, the check and the commit.</param>
/// <param name="Name">The step's name.</param>
public readonly record struct InstallProgress(int Step, int Count, string Name);
