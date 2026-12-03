using SecondLight.Core.Platform;

namespace SecondLight.Core.Library;

/// <summary>
/// What a game's files looked like when it was read: the executable, its folder (a mod dropped
/// beside it), the game folder and the install folder. A folder's time changes only when a direct
/// child is added or removed, so this is a hint, not proof.
/// </summary>
internal sealed record GameStamp(FileMark? Executable, FileMark? ExecutableFolder, FileMark? Folder, FileMark? InstallFolder)
{
    public static GameStamp Of(GameEntry game)
    {
        // The executable's folder is often the install folder, and at times the game folder: each is asked once.
        Dictionary<string, FileMark?> folders = [with(StringComparer.Ordinal)];
        FileMark? Folder(string? path) =>
            path is null ? null
            : folders.TryGetValue(Path.TrimEndingDirectorySeparator(path), out FileMark? mark) ? mark
            : folders[Path.TrimEndingDirectorySeparator(path)] = OfFolder(path);

        return new(OfFile(game.Executable), Folder(game.Executable is { } executable ? Path.GetDirectoryName(executable) : null), Folder(game.Folder), Folder(game.InstallFolder));
    }

    private static FileMark? OfFile(string? path) => Mark(path, path => new FileInfo(path) is { Exists: true } file ? new(Seconds(file.LastWriteTimeUtc), file.Length) : null);

    private static FileMark? OfFolder(string path) => Mark(path, path => new DirectoryInfo(path) is { Exists: true } folder ? new(Seconds(folder.LastWriteTimeUtc), null) : null);

    private static FileMark? Mark(string? path, Func<string, FileMark?> read)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            return read(path);
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            return null;
        }
    }

    private static long Seconds(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeSeconds();
}

/// <summary>A modification time in whole seconds, and a size for a file.</summary>
internal sealed record FileMark(long Time, long? Size);
