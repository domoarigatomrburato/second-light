using System.Collections.Concurrent;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.State;

/// <summary>
/// A store's notices, queued as its files tell them and taken by whoever shows them. Each kind's words are the text
/// <c>&lt;prefix&gt;&lt;kind&gt;</c> (<c>GameStateNewer</c>, <c>SettingsDamaged</c>), given the store's subject and, for a
/// damaged file, the name it is kept as.
/// </summary>
/// <param name="textPrefix">The store's text ids' prefix.</param>
internal sealed class StoreNotices(string textPrefix)
{
    private readonly ConcurrentQueue<StoreNotice> _queue = new();

    /// <summary>Queues <paramref name="kind"/> for <paramref name="folder"/>'s file <paramref name="fileName"/>, said of <paramref name="subject"/>.</summary>
    public void Add(StoreNoticeKind kind, string folder, string fileName, params object?[] subject)
    {
        string text = kind switch
        {
            StoreNoticeKind.NewerVersion => Texts.Format(textPrefix + "Newer", subject),
            StoreNoticeKind.Damaged => Texts.Format(textPrefix + "Damaged", [.. subject, fileName + CorruptFiles.Suffix]),
            StoreNoticeKind.Unreadable => Texts.Format(textPrefix + "Unreadable", subject),
            StoreNoticeKind.DiskFull => Texts.Format(textPrefix + "DiskFull", subject),
            _ => Texts.Format(textPrefix + "NotSaved", subject),
        };
        _queue.Enqueue(new(kind, folder, text));
    }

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
