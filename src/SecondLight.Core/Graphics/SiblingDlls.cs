using SecondLight.Core.Executables;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Graphics;

/// <summary>
/// The DLLs beside an executable that may name its renderer: up to 60 by name, not proxies, not
/// middleware that names every API, not ours, and loadable by the executable's process.
/// </summary>
internal static class SiblingDlls
{
    /// <summary>Sibling DLLs whose import tables are read at most, by name.</summary>
    private const int MaxSiblings = 60;

    /// <summary>The largest sibling DLLs whose strings are read.</summary>
    private const int MaxSiblingStrings = 6;

    private const long MinStringSibling = 512 * 1024;

    private const long MaxStringSibling = 64 * 1024 * 1024;

    // Reads are bounded ranges, so a few at once overlap the disk's latency without flooding it.
    private const int ParallelReads = 4;

    /// <summary>Renderer names in the siblings' import tables, then in the strings of the largest, in the order seen.</summary>
    public static async Task<List<NameFinding>> FindAsync(GameFolder game, CancellationToken cancellationToken)
    {
        string[] candidates = [.. Candidates(game)];
        ReadableExecutable?[] read = await ReadAllAsync(candidates, cancellationToken);
        List<NameFinding> seen = [];
        List<(string Path, long Size)> loadable = [];
        for (int index = 0; index < candidates.Length; index++)
        {
            (string path, ReadableExecutable? tables) = (candidates[index], read[index]);
            // A 32-bit process cannot load a 64-bit DLL, and an unreadable one says nothing.
            if (game.Fits(tables?.Bitness))
            {
                seen.AddRange(Imported(path, tables));
                loadable.Add((path, tables?.Size ?? Size(path)));
            }
        }

        foreach ((string path, _) in loadable.Where(dll => dll.Size is >= MinStringSibling and <= MaxStringSibling).OrderByDescending(dll => dll.Size).Take(MaxSiblingStrings))
        {
            IReadOnlySet<string> names = await NameSearch.NamesInAsync(path, cancellationToken);
            if (NameFinding.Best(names, ApiReason.SiblingString, Texts.Format("ApiWhereSiblingString", Path.GetFileName(path))) is { } named)
            {
                seen.Add(named);
            }
        }

        return seen;
    }

    // Each file's tables at its index, so the order of the candidates is kept.
    private static async Task<ReadableExecutable?[]> ReadAllAsync(string[] paths, CancellationToken cancellationToken)
    {
        var read = new ReadableExecutable?[paths.Length];
        await Parallel.ForAsync(
            0,
            paths.Length,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelReads, CancellationToken = cancellationToken },
            async (index, token) => read[index] = await Executable.ReadTablesAsync(paths[index], token));
        return read;
    }

    private static IEnumerable<NameFinding> Imported(string path, ReadableExecutable? tables)
    {
        string where = Texts.Format("ApiWhereSiblingImport", Path.GetFileName(path));
        return KnownFiles.Renderers
            .Where(renderer => tables?.Imports.Contains(renderer.Name) == true)
            .Select(renderer => new NameFinding(renderer.Name, renderer.Api, ApiReason.SiblingImport, where));
    }

    private static IEnumerable<string> Candidates(GameFolder game) =>
        game.Files
            .Where(file => file.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                && !KnownFiles.NotTheGame.Contains(file.Key)
                && !KnownFiles.NamesEveryApi.Contains(file.Key)
                && !game.Written.Contains(file.Key))
            .OrderBy(file => file.Key, StringComparer.OrdinalIgnoreCase)
            .Take(MaxSiblings)
            .Select(file => file.Value);

    // A file not read as an executable is still searched for strings. A file gone since the listing has no size; Exists never
    // throws, and Length then reads what it cached.
    private static long Size(string path)
    {
        FileInfo file = new(path);
        return file.Exists ? file.Length : 0;
    }
}
