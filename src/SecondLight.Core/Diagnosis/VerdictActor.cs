namespace SecondLight.Core.Diagnosis;

/// <summary>Who can act on a verdict.</summary>
public enum VerdictActor
{
    /// <summary>Nobody: nothing is wrong.</summary>
    None,

    /// <summary>This tool.</summary>
    Us,

    /// <summary>The person's antivirus, which took a file out.</summary>
    Antivirus,

    /// <summary>The project whose add-on or build runs the pass.</summary>
    Upstream,

    /// <summary>The person, in the game or the overlay.</summary>
    Person,

    /// <summary>NVIDIA, whose driver runtime faulted.</summary>
    Nvidia,
}
