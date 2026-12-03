namespace SecondLight.Core.Diagnosis;

/// <summary>Where on the chain from the install to a working pass a verdict stands (diagnosis.md, "Verdict classes").</summary>
public enum VerdictStage
{
    Working,

    InstallStopped,

    /// <summary>A file the install wrote went missing after it.</summary>
    FileMissing,

    NothingLoaded,

    HookRefused,

    /// <summary>Ours loaded and the feed never got going.</summary>
    FeedNeverStarted,

    /// <summary>Set up, and not switched on.</summary>
    NotSwitchedOn,

    /// <summary>Loaded, and what happened next is in no log the tool reads.</summary>
    CannotSee,

    AddonCrashed,

    ModelRefused,

    DriverRuntime,

    SecondHook,
}
