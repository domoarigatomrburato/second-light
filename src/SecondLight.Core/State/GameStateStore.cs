using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using SecondLight.Core.Platform;
using SecondLight.Core.Storage;

namespace SecondLight.Core.State;

/// <summary>
/// What the tool learned about each game (the last verdicts, the autopilot plan, the "aim for"
/// history, an install's failure note), one file per game: <c>&lt;root&gt;\games\&lt;key&gt;.json</c>,
/// keyed by <see cref="GameIdentity.Key"/>. Every file carries <c>"schema": 1</c> and its game's
/// <c>"folder"</c>, so the store can list every folder it knows.
/// </summary>
/// <remarks>
/// One writer: a process makes one instance and shares it, and across processes (the app and the
/// CLI) each file is written under a named mutex derived from its path (<see cref="StoreFile.MutexNameOf"/>),
/// re-read inside it. The calls are synchronous (the files are small, and the mutex belongs to the
/// thread that took it), and <see cref="Update"/> and <see cref="Drop"/> block while another writer
/// holds the file: call them off the UI thread.
/// </remarks>
public sealed class GameStateStore
{
    private const int Schema = 1;
    private const string Extension = ".json";

    private readonly string _folder;
    private readonly TimeProvider _time;
    private readonly Func<Stream, Stream> _through;
    private readonly Func<string, Mutex> _openMutex;
    private readonly ConcurrentDictionary<GameIdentity, StoreFile> _files = new();
    private readonly StoreNotices _notices = new("GameState");

    // What the last listing read of each state file; replaced whole by each listing.
    private volatile Dictionary<string, PeekedFile> _peeked = [];

    /// <param name="root">The tool's data folder, <c>%LOCALAPPDATA%\second-light</c>.</param>
    /// <param name="time">Times the waits between reads of a locked file.</param>
    public GameStateStore(string root, TimeProvider time)
        : this(root, time, file => file, NamedMutex.Open)
    {
    }

    /// <summary>
    /// The store, with every write's stream wrapped by <paramref name="through"/> (the full-drive tests
    /// fill the drive through it) and each game's mutex opened by <paramref name="openMutex"/> (the tests
    /// refuse it, as an elevated process's mutex refuses the app).
    /// </summary>
    internal GameStateStore(string root, TimeProvider time, Func<Stream, Stream> through, Func<string, Mutex> openMutex)
    {
        _folder = Path.Join(root, "games");
        _time = time;
        _through = through;
        _openMutex = openMutex;
    }

    /// <summary>A copy of the game's state: empty defaults when the store has none, never an exception.</summary>
    public GameState Read(GameIdentity game) => new(FileOf(game).Read());

    /// <summary>
    /// Applies <paramref name="change"/> to the game's state as the file holds it now and writes it.
    /// When it cannot be written (a newer version's file, a locked file, a full drive) the change is
    /// kept in memory for this process, a notice is queued, and the caller gets no exception.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <param name="change">Changes the state.</param>
    /// <param name="cancellationToken">Stops the wait for another writer, and the write.</param>
    public void Update(GameIdentity game, Action<GameState> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        FileOf(game).Update(document => change(new GameState(document)), cancellationToken);
    }

    /// <summary>
    /// Forgets the game: its file is deleted (a full uninstall). A newer version's file is left in
    /// place. When the file cannot be deleted, the game reads as dropped for this process (and is not
    /// listed) until a later drop deletes it or a later change is written over it, and a notice is queued.
    /// </summary>
    public void Drop(GameIdentity game, CancellationToken cancellationToken) => FileOf(game).Delete(cancellationToken);

    /// <summary>The folder of every game the store holds state for, on disk or kept in memory, sorted.</summary>
    public IReadOnlyList<string> Folders() => Listing().Folders;

    /// <summary>
    /// <see cref="Folders"/>, and whether the list is complete: not when the store's folder could not be listed, or a state file
    /// was skipped (unreadable, damaged, or naming no folder).
    /// </summary>
    internal StoreListing Listing()
    {
        IReadOnlyList<string>? files = DrivePaths.ListedFiles(_folder);
        bool complete = files is not null;
        SortedSet<string> folders = [with(StringComparer.OrdinalIgnoreCase)];
        Dictionary<string, PeekedFile> peeked = [];
        foreach (string file in (files ?? []).Where(file => file.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)))
        {
            if (Peek(file) is not { } read)
            {
                continue;
            }

            if (read.Folder is { } folder)
            {
                _ = folders.Add(folder);
            }
            else
            {
                complete = false;
            }

            if (read.Kept)
            {
                peeked[file] = read;
            }
        }

        _peeked = peeked;

        folders.UnionWith(_files.Where(file => file.Value.HasUnsaved).Select(file => file.Key.Folder));
        folders.ExceptWith(_files.Where(file => file.Value.DropPending).Select(file => file.Key.Folder));

        return new([.. folders], complete);
    }

    // The folder a state file names, read again only when its last write or length changed since the last listing; null when
    // the file is gone. A file read while locked is never kept, so the next listing tries it again.
    private PeekedFile? Peek(string file)
    {
        FileInfo info = new(file);
        if (!info.Exists)
        {
            return null;
        }

        if (_peeked.TryGetValue(file, out PeekedFile? kept) && kept.Written == info.LastWriteTimeUtc && kept.Length == info.Length)
        {
            return kept;
        }

        VersionedRead read = StoreFile.Peek(file, GameState.SchemaKey, Schema);
        if (read.State == JsonFileState.Missing)
        {
            return null;
        }

        string? folder = read.Document?[GameState.FolderKey] is JsonValue value && value.TryGetValue(out string? named) && named.Length > 0 ? named : null;
        return new(info.LastWriteTimeUtc, info.Length, folder, Kept: read.State != JsonFileState.Unreadable);
    }

    /// <summary>The notices queued since the last call, oldest first; each kind is queued once per game per process.</summary>
    public IReadOnlyList<StoreNotice> TakeNotices() => _notices.Take();

    private StoreFile FileOf(GameIdentity game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return _files.GetOrAdd(game, identity => new(
            Path.Join(_folder, identity.Key + Extension),
            _openMutex,
            GameState.SchemaKey,
            Schema,
            document => document[GameState.FolderKey] = identity.Folder,
            _time,
            kind => _notices.Add(kind, identity.Folder, identity.Key + Extension, identity.Folder),
            _through));
    }

    // A state file as a listing read it: its last write and length then, the folder it names (null when skipped), and whether
    // the next listing may reuse it.
    private sealed record PeekedFile(DateTime Written, long Length, string? Folder, bool Kept);
}

/// <summary>The folders a store lists, and whether that is every one it holds state for.</summary>
/// <param name="Folders">The folders, sorted.</param>
/// <param name="Complete">False when the store's folder could not be listed, or a state file was skipped.</param>
internal sealed record StoreListing(IReadOnlyList<string> Folders, bool Complete);
