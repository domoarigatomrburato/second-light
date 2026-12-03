namespace SecondLight.Core.Diagnosis;

/// <summary>Where on the chain from the install to a working pass a verdict stands (diagnosis.md, "Verdict classes").</summary>
public enum VerdictStage
{
    /// <summary>The neural pass ran.</summary>
    Working,

    /// <summary>The install stopped before it finished.</summary>
    InstallStopped,

    /// <summary>A file the install wrote went missing after it.</summary>
    FileMissing,

    /// <summary>Nothing of ours loaded into the game.</summary>
    NothingLoaded,

    /// <summary>The game refused the hook.</summary>
    HookRefused,

    /// <summary>Ours loaded and the feed never got going.</summary>
    FeedNeverStarted,

    /// <summary>Set up, and not switched on.</summary>
    NotSwitchedOn,

    /// <summary>Loaded, and what happened next is in no log the tool reads.</summary>
    CannotSee,

    /// <summary>The add-on crashed.</summary>
    AddonCrashed,

    /// <summary>The model refused to run.</summary>
    ModelRefused,

    /// <summary>The driver's runtime faulted.</summary>
    DriverRuntime,

    /// <summary>A second DLSS hook sits beside ours.</summary>
    SecondHook,
}
