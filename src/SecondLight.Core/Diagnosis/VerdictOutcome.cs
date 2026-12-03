namespace SecondLight.Core.Diagnosis;

/// <summary>What a verdict says about the route when the person has not answered whether the picture showed.</summary>
public enum VerdictOutcome
{
    /// <summary>The route worked.</summary>
    Worked,

    /// <summary>The route failed, as the logs or the person's own answer prove.</summary>
    Failed,

    /// <summary>Only the person can say.</summary>
    Unknown,

    /// <summary>The route never ran (the install stopped, a file went missing): never shared, never counted.</summary>
    NotAResult,
}
