using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>What a rollback and an uninstall tidy after a record's entries: leftover temporary files, and the folders it created.</summary>
internal static class FolderCleanup
{
    /// <summary>Removes the atomic write's leftover temporary files in the folders <paramref name="record"/> touched.</summary>
    /// <exception cref="IOException">A file could not be removed.</exception>
    public static async Task TemporaryFilesAsync(InstallRecord record, InstallPaths paths, string installFolder, InstallDisk disk)
    {
        IEnumerable<string> folders = record.Entries
            .Select(entry => Path.GetDirectoryName(paths.Full(entry.Path))!)
            .Concat(record.CreatedFolders.Select(paths.Full))
            .Append(Path.GetFullPath(installFolder))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(paths.Contains);
        foreach (string temporary in folders.SelectMany(DrivePaths.Files).Where(file => AtomicFile.IsTemporary(Path.GetFileName(file))))
        {
            await disk.DeleteAsync(temporary, CancellationToken.None);
        }
    }

    /// <summary>Removes the folder at <paramref name="folder"/> when it is there and empty; anything in it keeps it.</summary>
    /// <exception cref="IOException">The folder could not be removed.</exception>
    public static async Task IfEmptyAsync(string folder, InstallDisk disk)
    {
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            await disk.DeleteFolderAsync(folder);
        }
    }

    /// <summary>Removes the folders <paramref name="record"/> created, deepest first, each only when empty, but for those of <paramref name="kept"/>.</summary>
    /// <exception cref="IOException">A folder could not be removed.</exception>
    public static async Task CreatedFoldersAsync(InstallRecord record, InstallPaths paths, InstallDisk disk, IReadOnlySet<string> kept)
    {
        IEnumerable<string> created = record.CreatedFolders
            .Select(paths.Full)
            .Where(folder => !kept.Contains(folder) && paths.Contains(folder))
            .OrderByDescending(folder => folder.Length);
        foreach (string folder in created)
        {
            await IfEmptyAsync(folder, disk);
        }
    }
}
