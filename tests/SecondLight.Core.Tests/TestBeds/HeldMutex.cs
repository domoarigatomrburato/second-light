namespace SecondLight.Core.Tests.TestBeds;

/// <summary>A named mutex held by another thread, as another process would hold it, until disposed.</summary>
internal sealed class HeldMutex : IDisposable
{
    private readonly ManualResetEventSlim _taken = new();
    private readonly ManualResetEventSlim _release = new();
    private readonly Thread _owner;

    private HeldMutex(string name)
    {
        _owner = new(() =>
        {
            using Mutex mutex = new(false, name);
            _ = mutex.WaitOne();
            _taken.Set();
            _release.Wait();
            mutex.ReleaseMutex();
        });
        _owner.Start();
        _taken.Wait();
    }

    /// <summary>The mutex named <paramref name="name"/>, held once this returns.</summary>
    public static HeldMutex Take(string name) => new(name);

    public void Dispose()
    {
        _release.Set();
        _owner.Join();
        _taken.Dispose();
        _release.Dispose();
    }
}
