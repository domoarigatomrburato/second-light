using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>The seams a store bed hands its stores: a drive that can fill up, a mutex that can be refused, and points to act at.</summary>
internal sealed class StoreSeams
{
    /// <summary>While set, every write finds the drive full.</summary>
    public bool DriveFull { get; set; }

    /// <summary>While set, opening a mutex is refused, as an elevated CLI's mutex refuses the app.</summary>
    public bool MutexRefused { get; set; }

    /// <summary>Runs as each write opens its temporary file.</summary>
    public Action? DuringWrite { get; set; }

    /// <summary>Runs as a store opens a mutex, right before it waits to hold it: the point a test knows a writer is waiting.</summary>
    public Action? Opening { get; set; }

    /// <summary>A write's stream, through the drive that can fill up.</summary>
    public Stream Through(Stream file)
    {
        DuringWrite?.Invoke();
        return new FullDriveStream(file, () => DriveFull, FullDriveStream.HostError);
    }

    /// <summary>The mutex named, unless refused.</summary>
    public Mutex Open(string name)
    {
        if (MutexRefused)
        {
            throw new UnauthorizedAccessException($"Access to the mutex {name} is denied.");
        }

        Opening?.Invoke();
        return NamedMutex.Open(name);
    }
}
