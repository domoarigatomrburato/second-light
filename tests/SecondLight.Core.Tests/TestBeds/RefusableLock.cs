using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>Opens a service's job lock, or refuses it while told to, as an elevated copy of the tool's access list does.</summary>
internal sealed class RefusableLock
{
    /// <summary>While set, the lock cannot be opened.</summary>
    public bool Refused { get; set; }

    public Mutex Open(string name) => Refused ? throw new UnauthorizedAccessException("Access to the path is denied.") : NamedMutex.Open(name);
}
