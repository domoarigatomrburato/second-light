using SecondLight.Core.Library.Stores;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Library;

/// <summary>Games the person added by hand: a folder, or an executable.</summary>
public static class ManualGames
{
    private const string ExecutableExtension = ".exe";

    /// <summary>
    /// Reads the game at <paramref name="path"/>: an <c>.exe</c> is the executable and its only
    /// candidate, a folder runs the ranking. The answer says whether it was added, is already in
    /// <paramref name="library"/> (by folder or by executable), holds no executable, or is not there (a path no file system
    /// takes, with a NUL in it, included).
    /// A full path is taken in the host's form, so the entry's executable and folder agree whichever separator was given.
    /// Remembering the folder is the caller's.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<AddResult> AddAsync(string path, IReadOnlyList<GameEntry> library, GameReading context, CancellationToken cancellationToken)
    {
        if (HostForm(path) is not { } given)
        {
            return new AddPathNotFound(path);
        }

        path = given;

        GameRead read;
        string folder;
        if (IsExecutable(path))
        {
            folder = Path.GetDirectoryName(path)!;
            read = await GameReader.ReadPickedAsync(Found(folder, path), path, context, cancellationToken);
        }
        else if (DrivePaths.IsDirectory(path))
        {
            folder = path;
            read = await GameReader.ReadAsync(Found(folder), context, cancellationToken);
        }
        else
        {
            return new AddPathNotFound(path);
        }

        if (Named(read) is not { } entry)
        {
            return new NoExecutableToAdd(folder);
        }

        string addedFolder = ResolvedPath.Of(entry.Folder);
        string addedExecutable = ResolvedPath.Of(entry.Executable!);
        return library.FirstOrDefault(game => IsAt(game.Folder, addedFolder) || IsAt(game.Executable, addedExecutable)) is { } existing
            ? new AlreadyListed(existing)
            : new GameAdded(entry, read.Notes);
    }

    /// <summary>A remembered folder read as a <c>Manual</c> game, or null when it holds no executable.</summary>
    internal static async Task<GameRead?> ReadFolderAsync(string folder, GameReading context, CancellationToken cancellationToken) =>
        await ReadAsync(folder, context, cancellationToken) is { Entry.Executable: not null } read ? read : null;

    /// <summary>
    /// A folder read as a <c>Manual</c> game, named; one holding no executable comes back as read, its
    /// <see cref="GameEntry.Unsupported"/> saying so, with the record found at its root.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task<GameEntry> ReadEntryAsync(string folder, GameReading context, CancellationToken cancellationToken) =>
        (await ReadAsync(folder, context, cancellationToken)).Entry;

    // A folder read as a Manual game, named when it holds an executable.
    private static async Task<GameRead> ReadAsync(string folder, GameReading context, CancellationToken cancellationToken)
    {
        GameRead read = await GameReader.ReadAsync(Found(folder), context, cancellationToken);
        return Named(read) is { } entry ? read with { Entry = entry } : read;
    }

    // An emulator is named after itself; any other game after the nearest folder above the executable
    // that says something about the game.
    private static GameEntry? Named(GameRead read) =>
        read.Entry.Executable is { } executable ? read.Entry with { Name = read.Entry.Emulator?.Title ?? GameNames.DisplayNameFor(executable) } : null;

    // An executable at a drive's root leaves no folder name: it is named after itself.
    private static StoreGame Found(string folder, string? executable = null) =>
        new(StoreFiles.NonEmpty(StoreFiles.FolderName(folder)) ?? (executable is null ? "" : GameNames.DisplayNameFor(executable)), folder, GameSource.Manual, null);

    // A full path in the host's form; null for one no file system takes, with a NUL in it.
    private static string? HostForm(string path) =>
        path.Contains('\0', StringComparison.Ordinal) ? null : Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : path;

    private static bool IsExecutable(string path) =>
        Path.IsPathFullyQualified(path) && path.EndsWith(ExecutableExtension, StringComparison.OrdinalIgnoreCase) && DrivePaths.IsFile(path);

    private static bool IsAt(string? listed, string resolved) =>
        listed is not null && string.Equals(ResolvedPath.Of(listed), resolved, StringComparison.OrdinalIgnoreCase);
}
