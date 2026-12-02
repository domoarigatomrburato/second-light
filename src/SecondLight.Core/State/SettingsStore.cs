using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.State;

/// <summary>
/// The person's settings (platform.md, "Settings and the per-game state store"): <c>&lt;root&gt;\settings.json</c>, on the
/// per-game store's rules (one writer across processes under a named mutex, re-reading inside it, atomic writes, a schema
/// version, a newer file read and never written, a damaged one moved aside, unknown keys kept). Each key is read leniently: a
/// value of the wrong type reads as its default. The keys typed so far: <c>dlss_hold</c>, the game folders marked "keep its own".
/// </summary>
/// <remarks>
/// One per process, shared: the calls are synchronous (the file is small, and the mutex belongs to the thread that took it),
/// and a change blocks while another writer holds the file: call it off the UI thread.
/// </remarks>
public sealed partial class SettingsStore
{
    /// <summary>The file's name, in the tool's data folder.</summary>
    public const string FileName = "settings.json";

    private const string MutexName = @"Local\second-light-settings";
    private const string SchemaKey = "schema";
    private const int Schema = 1;
    private const string DlssHoldKey = "dlss_hold";

    private readonly StoreFile _file;
    private readonly ConcurrentQueue<StoreNotice> _notices = new();
    private readonly ILogger _logger;

    /// <param name="root">The tool's data folder, <c>%LOCALAPPDATA%\second-light</c>.</param>
    /// <param name="time">Times the waits between reads of a locked file.</param>
    /// <param name="logger">Where an entry that is ignored is said.</param>
    public SettingsStore(string root, TimeProvider time, ILogger<SettingsStore> logger)
        : this(root, time, logger, file => file, NamedMutex.Open)
    {
    }

    /// <summary>
    /// The store, with every write's stream wrapped by <paramref name="through"/> (the full-drive tests fill the drive through it)
    /// and its mutex opened by <paramref name="openMutex"/> (the tests refuse it, as an elevated process's mutex refuses the app).
    /// </summary>
    internal SettingsStore(string root, TimeProvider time, ILogger logger, Func<Stream, Stream> through, Func<string, Mutex> openMutex)
    {
        string path = Path.Join(root, FileName);
        _logger = logger;
        _file = new(path, MutexName, openMutex, SchemaKey, Schema, _ => { }, time, kind => _notices.Enqueue(new(kind, path, Explain(kind))), through);
    }

    /// <summary>
    /// The game folders marked "keep its own" (<c>dlss_hold</c>), each normalised as a game's identity. A value that is not a
    /// list reads as none; an entry that is not a string or does not normalise is ignored and logged, never an error.
    /// </summary>
    public IReadOnlyList<GameIdentity> DlssHold()
    {
        List<GameIdentity> held = [];
        JsonArray entries = Entries(_file.Read());
        for (int index = 0; index < entries.Count; index++)
        {
            if (Identity(entries[index]) is { } game)
            {
                held.Add(game);
            }
            else
            {
                LogIgnored(_logger, index);
            }
        }

        return held;
    }

    /// <summary>Whether <paramref name="game"/> is marked "keep its own".</summary>
    public bool IsHeld(GameIdentity game) => DlssHold().Contains(game);

    /// <summary>
    /// Marks <paramref name="game"/> "keep its own" or takes the mark back, however its folder was spelled in the file; the other
    /// entries, those that do not normalise included, are kept as they are. When it cannot be written the change is kept in
    /// memory for this process, a notice is queued, and the caller gets no exception.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for another writer, or writing.</exception>
    public void SetDlssHold(GameIdentity game, bool held, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        _file.Update(document => Hold(document, game, held), cancellationToken);
    }

    /// <summary>The notices queued since the last call, oldest first; each kind is queued once per process.</summary>
    public IReadOnlyList<StoreNotice> TakeNotices()
    {
        List<StoreNotice> taken = [];
        while (_notices.TryDequeue(out StoreNotice? notice))
        {
            taken.Add(notice);
        }

        return taken;
    }

    // The list's entries; none when the value is of another type.
    private static JsonArray Entries(JsonObject document) =>
        document.TryGetPropertyValue(DlssHoldKey, out JsonNode? value) && value is JsonArray entries ? entries : [];

    private static GameIdentity? Identity(JsonNode? entry) =>
        entry is JsonValue value && value.TryGetValue(out string? folder) ? GameIdentity.TryOf(folder) : null;

    private static void Hold(JsonObject document, GameIdentity game, bool held)
    {
        JsonArray entries = Entries(document);
        bool listed = entries.Any(entry => game.Equals(Identity(entry)));
        if (listed == held)
        {
            return;
        }

        JsonArray next = [.. entries.Where(entry => !game.Equals(Identity(entry))).Select(entry => entry?.DeepClone())];
        if (held)
        {
            next.Add(game.Folder);
        }

        document[DlssHoldKey] = next;
    }

    private static string Explain(StoreNoticeKind kind) => kind switch
    {
        StoreNoticeKind.NewerVersion => Texts.Text("SettingsNewer"),
        StoreNoticeKind.Damaged => Texts.Format("SettingsDamaged", FileName + CorruptFiles.Suffix),
        StoreNoticeKind.Unreadable => Texts.Text("SettingsUnreadable"),
        StoreNoticeKind.DiskFull => Texts.Text("SettingsDiskFull"),
        _ => Texts.Text("SettingsNotSaved"),
    };

    // The entry itself is not logged: the person may have typed it.
    [LoggerMessage(Level = LogLevel.Warning, Message = "settings.json's dlss_hold entry {Index} is no game folder: it is ignored")]
    private static partial void LogIgnored(ILogger logger, int index);
}
