namespace SecondLight.Core.Tests.TestBeds;

/// <summary>Owners of a named mutex that die holding it, as a process that crashed.</summary>
internal static class DeadOwners
{
    // The dead owners' handles, never closed: on Unix closing a held mutex's handle releases it, where it should be left abandoned.
    private static readonly List<Mutex> _handles = [];

    /// <summary>Takes the mutex named <paramref name="name"/> on a thread that then ends without releasing it.</summary>
    public static void Abandon(string name)
    {
        Thread owner = new(() =>
        {
            Mutex mutex = new(false, name);
            _ = mutex.WaitOne();
            lock (_handles)
            {
                _handles.Add(mutex);
            }
        });
        owner.Start();
        owner.Join();
    }
}
