using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>How an uninstall ended: it ran (with or without leftovers), it was refused before changing anything, or an error stopped it.</summary>
public abstract record UninstallOutcome
{
    private protected UninstallOutcome()
    {
    }

    /// <summary>Whether the folder held a transaction an earlier run left open, which this one finished first.</summary>
    public bool Recovered { get; init; }
}

/// <summary>The uninstall ran to its end.</summary>
/// <param name="Removed">How many items it removed or put back.</param>
/// <param name="Lines">A line per item: removed, restored, changed since install, set aside, could not be removed, not removed.</param>
/// <param name="Left">How many items could not be removed or put back: with a record, they stay on it for the next uninstall.</param>
public sealed record UninstallFinished(int Removed, IReadOnlyList<string> Lines, int Left) : UninstallOutcome
{
    /// <summary>Whether there was no usable record, so it cleaned up by known file names.</summary>
    public bool WithoutRecord { get; init; }

    /// <summary>Whether the record stays, still naming changes outside the folder's files that are not undone yet.</summary>
    public bool OutsideKept { get; init; }

    /// <summary>What became of each entry a layer's taking back released; empty for the uninstall.</summary>
    internal IReadOnlyList<Undone> Released { get; init; } = [];

    /// <summary>Whether nothing of the install is left.</summary>
    public bool Complete => Left == 0 && !OutsideKept;

    /// <summary>The final message: "Removed N items.", or what is left and what to do.</summary>
    public string Message
    {
        get
        {
            string message = Left == 0 ? Resources.Texts.Format("UninstallDone", Removed) : Resources.Texts.Format("UninstallLeft", Removed, Left);
            return OutsideKept ? message + " " + Resources.Texts.Text("UninstallOutsideKept") : message;
        }
    }
}

/// <summary>The uninstall was refused before anything was changed.</summary>
/// <param name="Reason">Why.</param>
public sealed record UninstallRefused(UninstallRefusal Reason) : UninstallOutcome
{
    /// <summary>Why the folder's record cannot be read, when that is the reason.</summary>
    public RecordProblem? Problem { get; init; }

    /// <summary>For <see cref="UninstallRefusal.GameRunning"/>, the running program's full path, when the refusal knows it.</summary>
    internal string? Program { get; init; }

    /// <summary>For <see cref="UninstallRefusal.BackupChanged"/>, the file whose backup is not the one recorded, relative to the game folder.</summary>
    public string? Path { get; init; }

    /// <summary>The refusal in words, ending with what to do.</summary>
    public string Text => Reason switch
    {
        UninstallRefusal.GameRunning => Resources.Texts.Text("UninstallRefusedGameRunning"),
        UninstallRefusal.RecordUnreadable => Resources.Texts.Text("UninstallRefusedRecordUnreadable"),
        UninstallRefusal.BackupChanged => Resources.Texts.Format("UninstallRefusedBackupChanged", Path),
        UninstallRefusal.RemovalUnfinished => Resources.Texts.Text("UninstallRefusedRemovalUnfinished"),
        UninstallRefusal.PlanConflict => Resources.Texts.Text("UninstallRefusedPlanConflict"),
        _ => Resources.Texts.Text("UninstallRefusedRecordElsewhere"),
    };
}

/// <summary>An error stopped the uninstall (the record could not be saved, a transaction left open could not be finished).</summary>
/// <param name="Note">The failure note kept for the folder.</param>
public sealed record UninstallFailed(FailureNote Note) : UninstallOutcome;

/// <summary>Why an uninstall was refused before changing anything.</summary>
public enum UninstallRefusal
{
    /// <summary>A program whose image lies in the install or game folder is running: its files are locked.</summary>
    GameRunning,

    /// <summary>The record is newer than this build, or cannot be read right now: it is not guessed at.</summary>
    RecordUnreadable,

    /// <summary>The record names a game folder outside the one being uninstalled from.</summary>
    RecordOutsideGameFolder,

    /// <summary>
    /// Taking a layer back met a backup that is not the file recorded, beside a file that is not the game's original again:
    /// nothing was changed (install.md, "Layers").
    /// </summary>
    BackupChanged,

    /// <summary>Taking a layer back met a removal left part way that it does not finish: the uninstall finishes it.</summary>
    RemovalUnfinished,

    /// <summary>Taking a layer back would touch a place outside the game folder, or one path twice, or lacks the registry it needs: a fault of the tool, reported with the log.</summary>
    PlanConflict,
}
