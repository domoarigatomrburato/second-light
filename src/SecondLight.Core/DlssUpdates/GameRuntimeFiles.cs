using SecondLight.Core.Executables;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.DlssUpdates;

/// <summary>One 64-bit DLSS runtime of a game.</summary>
/// <param name="Family">Which of the three runtimes it is.</param>
/// <param name="Path">Its path relative to the game folder, <c>/</c> separated.</param>
/// <param name="FullPath">Its full path as found.</param>
/// <param name="Version">Its stamped version; empty when none is readable.</param>
internal sealed record RuntimeFile(RuntimeFamily Family, string Path, string FullPath, string Version);

/// <summary>A game's 64-bit DLSS runtimes, by family then path, and whether the walk's folder budget ended the search.</summary>
/// <param name="Files">Every file found, copies of one runtime in several folders each listed.</param>
/// <param name="SearchStoppedEarly">The walk ran out of its folder budget: more files may exist.</param>
internal sealed record GameRuntimeFiles(IReadOnlyList<RuntimeFile> Files, bool SearchStoppedEarly);

/// <summary>
/// Reads which of NVIDIA's three DLSS runtimes a game holds and their versions: the bounded walk's finds, the same names
/// directly in the game folder and the install folder, and the paths the caller names. One file per resolved path; only x64
/// images; nothing under the feeder's <c>host64</c> folder. Reading writes nothing and hashes nothing.
/// </summary>
internal static class GameRuntimeFilesReader
{
    private static readonly Func<string, bool> _isRuntime = name => RuntimeFamilies.Of(name) is not null;

    /// <summary>The game's runtime files.</summary>
    /// <param name="gameFolder">The game's library folder, walked; made full and without a trailing separator here.</param>
    /// <param name="installFolder">The folder the tool installs into, looked in directly when it lies inside the game folder.</param>
    /// <param name="extraPaths">
    /// Files the caller knows of (the record's DLSS update entries), relative to the game folder with either slash, or full;
    /// those that exist inside the game folder count, and a path leading out of it, by its spelling or through a link, is ignored.
    /// </param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GameRuntimeFiles> ReadAsync(string gameFolder, string installFolder, IReadOnlyList<string> extraPaths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(extraPaths);
        string game = PathParts.FullFolder(gameFolder);
        (List<string> paths, bool stoppedEarly) = await Task.Run(() => Find(game, Path.GetFullPath(installFolder, game), extraPaths, cancellationToken), cancellationToken);
        return new(await ReadAllAsync(game, paths, cancellationToken), stoppedEarly);
    }

    // The x64 images among the paths with their versions, by family, then path.
    private static async Task<RuntimeFile[]> ReadAllAsync(string game, List<string> paths, CancellationToken cancellationToken)
    {
        List<RuntimeFile> files = [];
        foreach (string path in paths)
        {
            if (RuntimeFamilies.Of(Path.GetFileName(path)) is { } family && await Executable.X64VersionAsync(path, cancellationToken) is { } version)
            {
                files.Add(new(family, RecordPaths.Key(Path.GetRelativePath(game, path)), path, version));
            }
        }

        return [.. files.OrderBy(file => file.Family).ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)];
    }

    // Every candidate path, one per resolved path and none under the helper folder, and whether the walk's budget ended it.
    private static (List<string> Paths, bool StoppedEarly) Find(string game, string install, IReadOnlyList<string> extraPaths, CancellationToken cancellationToken)
    {
        string resolvedGame = ResolvedPath.Of(game);
        bool InGame(string path) => PathParts.IsAtOrBelow(resolvedGame, ResolvedPath.Of(path));
        string[] direct = [.. new[] { game, install }.Where(InGame).DistinctBy(ResolvedPath.Of, StringComparer.OrdinalIgnoreCase)];
        RuntimeSearch search = RuntimeWalk.Search(game, _isRuntime, direct, new SharedListings(), cancellationToken);
        IEnumerable<string> found = search.Hits.Select(hit => hit.Path)
            .Concat(direct.SelectMany(folder => RuntimeWalk.FilesIn(folder, _isRuntime, cancellationToken)))
            .Concat(extraPaths.Select(path => Inside(game, path)).OfType<string>().Where(path => _isRuntime(Path.GetFileName(path)) && File.Exists(path) && InGame(path)));

        ResolvedPathSet seen = new();
        return ([.. found.Where(path => !UnderHelperFolder(game, path) && seen.Add(path))], search.StoppedEarly);
    }

    // A recorded path is untrusted: the full path of one inside the game folder, null for one leading out of it.
    private static string? Inside(string game, string path)
    {
        string? relative = Path.IsPathFullyQualified(path) ? RecordPaths.KeyBelow(game, path) : path;
        return relative is not null && RecordPaths.IsInside(relative) ? RecordPaths.Full(game, relative) : null;
    }

    // The feeder's helper folder holds its own runtimes, never the game's.
    private static bool UnderHelperFolder(string game, string path) =>
        PathParts.RelativeParts(game, Path.GetFullPath(path))?.Contains(RecordNames.HelperFolder, StringComparer.OrdinalIgnoreCase) == true;
}
