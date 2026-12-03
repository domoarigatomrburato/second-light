namespace SecondLight.Core.Diagnosis;

/// <summary>
/// One verdict of the catalogue (diagnosis.md, "The verdict catalogue"): its stable id, its class, and the resource
/// <c>Verdict.&lt;id&gt;</c> its text lives under.
/// </summary>
public sealed class VerdictKind
{
    internal VerdictKind(string id, VerdictStage stage, VerdictActor actor, bool routeFailed, bool notARoute, bool provesFailure)
    {
        Id = id;
        Stage = stage;
        Actor = actor;
        RouteFailed = routeFailed;
        NotARoute = notARoute;
        ProvesFailure = provesFailure;
    }

    /// <summary>The stable id tests and shared results name the verdict by, such as <c>crash.feed-recorded</c>.</summary>
    public string Id { get; }

    public VerdictStage Stage { get; }

    public VerdictActor Actor { get; }

    /// <summary>Whether another route may help, so the "try another route" offer is made.</summary>
    public bool RouteFailed { get; }

    /// <summary>Whether the verdict is about how the game was set up or started: no other route is offered, and a shared result never counts it against the route.</summary>
    public bool NotARoute { get; }

    /// <summary>
    /// Whether the verdict is a failure whatever its stage says: the person's own answer produced it (diagnosis.md gives a
    /// ReShade <c>d3d9.dll</c> in front of DXVK the same outcome; that verdict comes with the M8 rows).
    /// </summary>
    public bool ProvesFailure { get; }

    /// <summary>The outcome with no answer from the person to "did the picture show?", from the stage (diagnosis.md, "Verdict classes").</summary>
    public VerdictOutcome Outcome => Stage switch
    {
        VerdictStage.Working => VerdictOutcome.Worked,
        VerdictStage.InstallStopped or VerdictStage.FileMissing => VerdictOutcome.NotAResult,
        _ when ProvesFailure => VerdictOutcome.Failed,
        VerdictStage.NotSwitchedOn or VerdictStage.CannotSee or VerdictStage.SecondHook => VerdictOutcome.Unknown,
        _ => VerdictOutcome.Failed,
    };

    /// <summary>The resource id of the verdict's text, which takes numbered placeholders for what it names.</summary>
    public string TextId => "Verdict." + Id;
}
