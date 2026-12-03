namespace SecondLight.Core.Diagnosis;

/// <summary>
/// One verdict of the catalogue (diagnosis.md, "The verdict catalogue"): its stable id, its class, and the resource
/// <c>Verdict.&lt;id&gt;</c> its text lives under. The actor, the route class and the outcome follow from the stage
/// (diagnosis.md, "Verdict classes") and the two marks a row carries.
/// </summary>
public sealed class VerdictKind
{
    internal VerdictKind(string id, VerdictStage stage, bool notARoute, bool provesFailure)
    {
        Id = id;
        Stage = stage;
        NotARoute = notARoute;
        ProvesFailure = provesFailure;
    }

    /// <summary>The stable id tests and shared results name the verdict by, such as <c>crash.feed-recorded</c>.</summary>
    public string Id { get; }

    public VerdictStage Stage { get; }

    /// <summary>Whether the verdict is about how the game was set up or started: no other route is offered, and a shared result never counts it against the route.</summary>
    public bool NotARoute { get; }

    /// <summary>
    /// Whether the verdict is a failure whatever its stage says: the person's own answer produced it (diagnosis.md gives a
    /// ReShade <c>d3d9.dll</c> in front of DXVK the same outcome; that verdict comes with the M8 rows).
    /// </summary>
    public bool ProvesFailure { get; }

    /// <summary>Who can act on the verdict: its stage's, or the person when the person's own answer produced it.</summary>
    public VerdictActor Actor => ProvesFailure ? VerdictActor.Person : Stage switch
    {
        VerdictStage.Working => VerdictActor.None,
        VerdictStage.FileMissing => VerdictActor.Antivirus,
        VerdictStage.HookRefused or VerdictStage.FeedNeverStarted or VerdictStage.AddonCrashed or VerdictStage.ModelRefused => VerdictActor.Upstream,
        VerdictStage.NotSwitchedOn or VerdictStage.SecondHook => VerdictActor.Person,
        VerdictStage.DriverRuntime => VerdictActor.Nvidia,
        _ => VerdictActor.Us,
    };

    /// <summary>Whether another route may help, so the "try another route" offer is made: a route-failed stage, unless the verdict is not about the route.</summary>
    public bool RouteFailed =>
        !NotARoute && Stage is VerdictStage.NothingLoaded or VerdictStage.HookRefused or VerdictStage.FeedNeverStarted or VerdictStage.AddonCrashed or VerdictStage.ModelRefused;

    /// <summary>The outcome with no answer from the person to "did the picture show?".</summary>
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

    /// <summary>The verdict's text with <paramref name="values"/> in its placeholders.</summary>
    /// <exception cref="ArgumentException">The text takes another count of values.</exception>
    public string Text(params object?[] values) => CatalogueText.Format(TextId, values);

    /// <summary>
    /// The verdict's <c>.named</c> text, which a verdict that sends the person to "the executable that draws" has, with the
    /// likely one the folder holds as its last value.
    /// </summary>
    /// <exception cref="ArgumentException">The text takes another count of values.</exception>
    public string NamedText(params object?[] values) => CatalogueText.Format(TextId + ".named", values);
}
