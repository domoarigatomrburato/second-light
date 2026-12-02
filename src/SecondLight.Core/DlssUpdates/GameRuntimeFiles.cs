using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.DlssUpdates;

/// <summary>One 64-bit DLSS runtime of a game.</summary>
/// <param name="Family">Which of the three runtimes it is.</param>
/// <param name="Path">Its path relative to the game folder.</param>
/// <param name="FullPath">Its full path as found.</param>
/// <param name="Version">Its stamped version; empty when none is readable.</param>
public sealed record RuntimeFile(RuntimeFamily Family, string Path, string FullPath, string Version);

/// <summary>A game's 64-bit DLSS runtimes, by family then path, and whether the walk's folder budget ended the search.</summary>
/// <param name="Files">Every file found, copies of one runtime in several folders each listed.</param>
/// <param name="SearchStoppedEarly">The walk ran out of its folder budget: more files may exist.</param>
public sealed record GameRuntimeFiles(IReadOnlyList<RuntimeFile> Files, bool SearchStoppedEarly);

/// <summary>
/// Reads which of NVIDIA's three DLSS runtimes a game holds and their versions: the bounded walk's finds, the same names
/// directly in the game folder and the install folder, and the paths the caller names. One file per resolved path; only x64
/// images; nothing under the feeder's <c>host64</c> folder. Reading writes nothing and hashes nothing.
/// </summary>
public static class GameRuntimeFilesReader
{
    private static readonly Func<string, bool> _isRuntime = name => RuntimeFamilies.Of(name) is not null;

    /// <summary>The game's runtime files.</summary>
    /// <param name="gameFolder">The game's library folder, walked.</param>
    /// <param name="installFolder">The folder the tool installs into, looked in directly.</param>
    /// <param name="extraPaths">Files the caller knows of (the record's DLSS update entries), relative to the game folder or full; those that exist count.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GameRuntimeFiles> ReadAsync(string gameFolder, string installFolder, IReadOnlyList<string> extraPaths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(extraPaths);
        string game = Path.GetFullPath(gameFolder);
        string install = Path.GetFullPath(installFolder, game);
        string[] direct = [game, install];
        RuntimeSearch search = await Task.Run(() => RuntimeWalk.Search(game, _isRuntime, direct, new SharedListings(), cancellationToken), cancellationToken);

        IEnumerable<string> found = search.Hits.Select(hit => hit.Path)
            .Concat(direct.SelectMany(folder => RuntimeWalk.FilesIn(folder, _isRuntime, cancellationToken)))
            .Concat(Existing(game, extraPaths));
        return new(await ListAsync(game, found, cancellationToken), search.StoppedEarly);
    }

    // One entry per resolved path, x64 images only, nothing under the helper folder; by family, then path.
    private static async Task<RuntimeFile[]> ListAsync(string game, IEnumerable<string> found, CancellationToken cancellationToken)
    {
        ResolvedPathSet seen = new();
        List<RuntimeFile> files = [];
        foreach (string path in found)
        {
            string relative = Path.GetRelativePath(game, path);
            if (UnderHelperFolder(relative) || !seen.Add(path))
            {
                continue;
            }

            if (await RuntimeVersions.ReadX64Async(path, cancellationToken) is { } version)
            {
                files.Add(new(RuntimeFamilies.Of(Path.GetFileName(path))!.Value, relative, path, version));
            }
        }

        return [.. files.OrderBy(file => file.Family).ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)];
    }

    // The caller's paths that name a runtime and exist.
    private static IEnumerable<string> Existing(string game, IReadOnlyList<string> extraPaths) =>
        extraPaths.Select(path => Path.GetFullPath(HostSeparators(path), game))
            .Where(path => _isRuntime(Path.GetFileName(path)) && File.Exists(path));

    // A record spells its paths with either slash.
    private static string HostSeparators(string path) =>
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    // The feeder's helper folder holds its own runtimes, never the game's.
    private static bool UnderHelperFolder(string relative) =>
        relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar])
            .Any(part => string.Equals(part, RecordNames.HelperFolder, StringComparison.OrdinalIgnoreCase));
}
