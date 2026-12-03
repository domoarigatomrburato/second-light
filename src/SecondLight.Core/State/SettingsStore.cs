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
/// One per process, shared, which the composition root builds: the calls are synchronous (the file is small, and the mutex
/// belongs to the thread that took it), and a change blocks while another writer holds the file: call it off the UI thread.
/// </remarks>
public sealed partial class SettingsStore
{
    /// <summary>The file's name, in the tool's data folder.</summary>
    public const string FileName = "settings.json";

    private const string SchemaKey = "schema";
    private const int Schema = 1;

    // Of the SHA-256's 64 hex digits, the mutex name keeps the first 32, as a game's state key does.
    private const int MutexDigits = 32;

    private readonly StoreFile _file;
    private readonly StoreNotices _notices = new();
    private readonly FolderList _dlssHold;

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
        _file = new(path, MutexNameOf(path), openMutex, SchemaKey, Schema, _ => { }, time, kind => _notices.Add(new(kind, path, Explain(kind))), through);
        _dlssHold = new("dlss_hold", logger);
    }

    /// <summary>
    /// The game folders marked "keep its own" (<c>dlss_hold</c>), each normalised as a game's identity. A value that is not a
    /// list reads as none; an entry that is not a string or does not normalise is ignored, logged once, never an error.
    /// </summary>
    public IReadOnlySet<GameIdentity> DlssHold() => _dlssHold.Read(_file.Read());

    /// <summary>
    /// Marks <paramref name="game"/> "keep its own" or takes the mark back, however its folder was spelled in the file; the other
    /// entries, those that do not normalise included, are kept as they are. When it cannot be written the change is kept in
    /// memory for this process, a notice is queued, and the caller gets no exception.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for another writer, or writing.</exception>
    public void SetDlssHold(GameIdentity game, bool held, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        _file.Update(document => _dlssHold.Set(document, game, held), cancellationToken);
    }

    /// <summary>The notices queued since the last call, oldest first; each kind is queued once per process.</summary>
    public IReadOnlyList<StoreNotice> TakeNotices() => _notices.Take();

    /// <summary>The settings file's mutex, the same in every process: named after the file's full path, upper-cased invariantly.</summary>
    internal static string MutexNameOf(string path) =>
        @"Local\second-light-settings-" + FileDigest.Key(Path.GetFullPath(path).ToUpperInvariant(), MutexDigits).ToUpperInvariant();

    private static string Explain(StoreNoticeKind kind) => kind switch
    {
        StoreNoticeKind.NewerVersion => Texts.Text("SettingsNewer"),
        StoreNoticeKind.Damaged => Texts.Format("SettingsDamaged", FileName + CorruptFiles.Suffix),
        StoreNoticeKind.Unreadable => Texts.Text("SettingsUnreadable"),
        StoreNoticeKind.DiskFull => Texts.Text("SettingsDiskFull"),
        _ => Texts.Text("SettingsNotSaved"),
    };

    // The entry itself is not logged: the person may have typed it.
    [LoggerMessage(Level = LogLevel.Warning, Message = "settings.json's {Key} entry {Index} is no game folder: it is ignored")]
    private static partial void LogIgnored(ILogger logger, string key, int index);

    /// <summary>
    /// One key holding a list of game folders: read as their identities, normalised again only when the list changed, each
    /// ignored entry logged once per process.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="logger">Where an ignored entry is said.</param>
    private sealed class FolderList(string key, ILogger logger)
    {
        private readonly Lock _lock = new();
        private readonly HashSet<string> _ignored = [with(StringComparer.Ordinal)];
        private (string Raw, IReadOnlySet<GameIdentity> Folders)? _read;

        /// <summary>The folders <paramref name="document"/> lists under the key.</summary>
        public IReadOnlySet<GameIdentity> Read(JsonObject document)
        {
            JsonArray entries = Entries(document);
            string raw = entries.ToJsonString();
            lock (_lock)
            {
                if (_read is { } read && read.Raw == raw)
                {
                    return read.Folders;
                }
            }

            HashSet<GameIdentity> folders = [];
            for (int index = 0; index < entries.Count; index++)
            {
                if (Identity(entries[index]) is { } game)
                {
                    _ = folders.Add(game);
                }
                else
                {
                    Ignored(entries[index], index);
                }
            }

            lock (_lock)
            {
                _read = (raw, folders);
            }

            return folders;
        }

        /// <summary>Lists <paramref name="game"/> under the key, or takes it out, however spelled; every other entry kept as it is.</summary>
        public void Set(JsonObject document, GameIdentity game, bool listed)
        {
            JsonArray entries = Entries(document);
            JsonNode?[] others = [.. entries.Where(entry => !game.Equals(Identity(entry)))];
            if ((others.Length < entries.Count) == listed)
            {
                return;
            }

            JsonArray next = [.. others.Select(entry => entry?.DeepClone())];
            if (listed)
            {
                next.Add((JsonNode)JsonValue.Create(game.Folder));
            }

            document[key] = next;
        }

        // The list's entries; none when the value is of another type.
        private JsonArray Entries(JsonObject document) =>
            document.TryGetPropertyValue(key, out JsonNode? value) && value is JsonArray entries ? entries : [];

        private static GameIdentity? Identity(JsonNode? entry) =>
            entry is JsonValue value && value.TryGetValue(out string? folder) ? GameIdentity.TryOf(folder) : null;

        private void Ignored(JsonNode? entry, int index)
        {
            bool first;
            lock (_lock)
            {
                first = _ignored.Add(entry?.ToJsonString() ?? "null");
            }

            if (first)
            {
                LogIgnored(logger, key, index);
            }
        }
    }
}
