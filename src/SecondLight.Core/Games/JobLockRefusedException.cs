namespace SecondLight.Core.Games;

/// <summary>
/// The job lock cannot be opened: another copy of the tool running as administrator made it with an access list this one is
/// refused by, and holds it until it is closed. No job ran.
/// </summary>
public sealed class JobLockRefusedException : Exception
{
    internal JobLockRefusedException(Exception innerException)
        : base("Another copy of Second Light running as administrator holds the job lock: close it, then try again.", innerException)
    {
    }
}
