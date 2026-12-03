using System.Collections.Concurrent;

namespace SecondLight.Core.State;

/// <summary>A store's notices, queued as its files tell them and taken by whoever shows them.</summary>
internal sealed class StoreNotices
{
    private readonly ConcurrentQueue<StoreNotice> _queue = new();

    public void Add(StoreNotice notice) => _queue.Enqueue(notice);

    /// <summary>The notices queued since the last call, oldest first.</summary>
    public IReadOnlyList<StoreNotice> Take()
    {
        List<StoreNotice> taken = [];
        while (_queue.TryDequeue(out StoreNotice? notice))
        {
            taken.Add(notice);
        }

        return taken;
    }
}
