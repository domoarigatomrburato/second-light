namespace SecondLight.Core.DlssUpdates;

/// <summary>Why a DLSS update or restore of one game wrote nothing, or what stopped it: every refusal and failure has one.</summary>
public enum DlssRefusalKind
{
    /// <summary>The game is not 64-bit: NVIDIA publishes these runtimes for 64-bit Windows only.</summary>
    NotX64,

    /// <summary>The game has no executable, or its architecture could not be read: it is not known to be 64-bit.</summary>
    ArchitectureUnknown,

    /// <summary>A program from the game or install folder is running.</summary>
    Running,

    /// <summary>An anti-cheat is installed with the game (or a folder could not be read to tell), and the caller did not allow it.</summary>
    AntiCheat,

    /// <summary>The person marked the game "keep its own", and the caller did not allow it.</summary>
    Kept,

    /// <summary>Nothing to do: no runtime found, none behind, or no DLSS update entry to take back.</summary>
    Nothing,

    /// <summary>NVIDIA's build list could not be read, or a file could not be downloaded or failed its checks.</summary>
    Offline,

    /// <summary>A target changed while the update was downloading.</summary>
    Changed,

    /// <summary>The folder cannot be written, or Windows refused a change: the game rolled back.</summary>
    ReadOnly,

    /// <summary>The folder's record cannot be read, belongs elsewhere, or an open one could not be finished: install's own texts.</summary>
    Record,

    /// <summary>The drive has not the room: install's own texts.</summary>
    Space,

    /// <summary>Another program holds a file the job changes: install's own texts.</summary>
    Held,

    /// <summary>A restore met a backup that is not the file recorded, beside a file that is not the game's original again.</summary>
    BackupChanged,
}

/// <summary>Why a DLSS job wrote nothing or stopped, in words.</summary>
/// <param name="Kind">The refusal's kind.</param>
/// <param name="Text">The text, saying "Nothing was changed" only when that is true.</param>
public sealed record DlssRefusal(DlssRefusalKind Kind, string Text);

/// <summary>A runtime the update replaced.</summary>
/// <param name="Family">Which runtime.</param>
/// <param name="Path">Relative to the game folder.</param>
/// <param name="OldVersion">The version replaced; empty when it had none readable.</param>
/// <param name="NewVersion">NVIDIA's version written.</param>
/// <param name="BackedUp">Whether this run backed up the game's own file (it is kept beside the new one).</param>
public sealed record ReplacedRuntime(RuntimeFamily Family, string Path, string OldVersion, string NewVersion, bool BackedUp);

/// <summary>A runtime the update did not replace, and why.</summary>
/// <param name="Family">Which runtime.</param>
/// <param name="Path">Relative to the game folder.</param>
/// <param name="Reason">Why, in the words of the update's step 4.</param>
public sealed record SkippedRuntime(RuntimeFamily Family, string Path, string Reason);

/// <summary>How a DLSS update of one game ended: what it replaced, skipped and noted, or why it changed nothing.</summary>
public sealed record DlssUpdateOutcome
{
    /// <summary>NVIDIA's newest as this run read it; null when the run stopped before asking, or NVIDIA did not answer.</summary>
    public RuntimeStamps? Newest { get; init; }

    /// <summary>The runtimes replaced; empty unless the update committed.</summary>
    public IReadOnlyList<ReplacedRuntime> Replaced { get; init; } = [];

    /// <summary>The runtimes left as they are, each with its reason.</summary>
    public IReadOnlyList<SkippedRuntime> Skipped { get; init; } = [];

    /// <summary>The lines of the entries dropped and the backups superseded.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>The transaction's warnings, the files that vanished after being written included; empty unless the update committed.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Why nothing was replaced; null when the update committed.</summary>
    public DlssRefusal? Refusal { get; init; }
}

/// <summary>What became of one DLSS update entry restore original took back.</summary>
/// <param name="Family">Which runtime.</param>
/// <param name="Path">Relative to the game folder.</param>
/// <param name="Report">The restore table's report, the family left to the caller.</param>
/// <param name="Restored">Whether the game's own was put back by this restore.</param>
public sealed record RestoredRuntime(RuntimeFamily Family, string Path, string Report, bool Restored);

/// <summary>How a restore original of one game ended: a report per entry taken back, or why it changed nothing.</summary>
public sealed record DlssRestoreOutcome
{
    /// <summary>A report per entry taken back; empty unless it committed.</summary>
    public IReadOnlyList<RestoredRuntime> Restored { get; init; } = [];

    /// <summary>Why nothing was taken back; null when it committed.</summary>
    public DlssRefusal? Refusal { get; init; }
}
