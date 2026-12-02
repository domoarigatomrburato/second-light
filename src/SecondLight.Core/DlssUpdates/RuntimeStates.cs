using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>Where a listed runtime stands, read from the record and the disk (dlss-updates.md, "The states of a file").</summary>
public enum RuntimeState
{
    /// <summary>No entry of the record names the path: the game's own.</summary>
    Original,

    /// <summary>A DLSS update entry names it and the file is there.</summary>
    Updated,

    /// <summary>A DLSS 5 install's entry names it, with the game's file as its original: the update leaves it alone.</summary>
    Install,

    /// <summary>A DLSS update entry names it, the file is gone, and its backup is there.</summary>
    Missing,
}

/// <summary>One runtime of a game as the DLSS update reads it.</summary>
/// <param name="Family">Which of the three runtimes it is.</param>
/// <param name="Path">Its path relative to the game folder, <c>/</c> separated.</param>
/// <param name="FullPath">Its full path.</param>
/// <param name="Version">The version stamped in the file there; empty when none is readable or the file is gone.</param>
/// <param name="State">Where it stands.</param>
/// <param name="OwnVersion">For an updated or missing file, the game's own version, read from its backup (empty when unreadable); null otherwise.</param>
public sealed record GameRuntime(RuntimeFamily Family, string Path, string FullPath, string Version, RuntimeState State, string? OwnVersion)
{
    /// <summary>
    /// Whether the file is behind <paramref name="newest"/> (dlss-updates.md, "Is a file behind"): there is a newest for its family,
    /// it is neither the DLSS 5 install's nor missing, it has a readable version, and that version is lower.
    /// </summary>
    public bool IsBehind(RuntimeStamps? newest) =>
        State is RuntimeState.Original or RuntimeState.Updated && RuntimeVersions.IsBehind(Version, newest?.VersionOf(Family));
}

/// <summary>A game's runtimes with their states, by family then path, and whether the walk's folder budget ended the search.</summary>
/// <param name="Files">Every runtime listed.</param>
/// <param name="SearchStoppedEarly">The walk ran out of its folder budget: more files may exist.</param>
public sealed record GameRuntimeStates(IReadOnlyList<GameRuntime> Files, bool SearchStoppedEarly);

/// <summary>Each family's label as the page and the command line show it.</summary>
public static class RuntimeLabels
{
    /// <summary>The family's label (<c>super resolution</c>).</summary>
    public static string Of(RuntimeFamily family) => Texts.Text(family switch
    {
        RuntimeFamily.SuperResolution => "DlssLabelSuperResolution",
        RuntimeFamily.FrameGeneration => "DlssLabelFrameGeneration",
        _ => "DlssLabelRayReconstruction",
    });
}

/// <summary>
/// Reads a game's runtimes with their states: <see cref="GameRuntimeFilesReader"/> over the game and install folders with the
/// record's DLSS update entries as extra paths, each file's state from the record, and a missing file from its entry. A DLSS 5
/// install's runtime placed where the game had none is not listed; a DLSS update entry whose name is no runtime's is logged and
/// not listed. Writes nothing, hashes nothing, takes no lock.
/// </summary>
internal static class RuntimeStateReader
{
    /// <summary>The runtimes of the game in <paramref name="gameFolder"/>, read with <paramref name="recorded"/>, the record in <paramref name="installFolder"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GameRuntimeStates> ReadAsync(string gameFolder, string installFolder, RecordedInstall? recorded, ILogger logger, CancellationToken cancellationToken)
    {
        string game = RecordPaths.Folder(gameFolder);
        RecordedRuntimes entries = new(game, recorded, logger);
        GameRuntimeFiles found = await GameRuntimeFilesReader.ReadAsync(game, installFolder, entries.UpdatePaths, cancellationToken);
        List<GameRuntime> files = [];
        foreach (RuntimeFile file in found.Files)
        {
            files.AddIfAny(await entries.StateOfAsync(file, cancellationToken));
        }

        files.AddRange(await entries.MissingAsync(found.Files, cancellationToken));
        return new([.. files.OrderBy(file => file.Family).ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)], found.SearchStoppedEarly);
    }

    private static void AddIfAny(this List<GameRuntime> files, GameRuntime? file)
    {
        if (file is not null)
        {
            files.Add(file);
        }
    }
}

/// <summary>The record's side of a game's runtimes: the entries standing for files inside the game folder, by path.</summary>
internal sealed partial class RecordedRuntimes
{
    private readonly string _game;
    private readonly RecordEntry[] _entries;

    /// <param name="game">The game folder, full.</param>
    /// <param name="recorded">The folder's record.</param>
    /// <param name="logger">Where a DLSS update entry naming no runtime is said.</param>
    public RecordedRuntimes(string game, RecordedInstall? recorded, ILogger logger)
    {
        _game = game;
        _entries = [.. recorded?.Record?.Placed.Where(entry => RecordPaths.IsInside(entry.Path)) ?? []];
        foreach (RecordEntry entry in Updates.Where(entry => RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is null))
        {
            LogNotARuntime(logger, entry.Path);
        }
    }

    /// <summary>The paths of the DLSS update's entries, as recorded.</summary>
    public IReadOnlyList<string> UpdatePaths => [.. Updates.Select(entry => entry.Path)];

    private IEnumerable<RecordEntry> Updates => _entries.Where(entry => entry.Layer == RecordLayer.DlssUpdate);

    /// <summary>The file found with its state; null for a DLSS 5 install's runtime placed where the game had none.</summary>
    public async Task<GameRuntime?> StateOfAsync(RuntimeFile file, CancellationToken cancellationToken)
    {
        string path = RecordPaths.Key(file.Path);
        RecordEntry? entry = At(path);
        return entry switch
        {
            null => new(file.Family, path, file.FullPath, file.Version, RuntimeState.Original, null),
            { Layer: RecordLayer.DlssUpdate } => new(file.Family, path, file.FullPath, file.Version, RuntimeState.Updated, await OwnVersionAsync(file.FullPath, entry, cancellationToken)),
            { Original: not null } => new(file.Family, path, file.FullPath, file.Version, RuntimeState.Install, null),
            _ => null,
        };
    }

    /// <summary>The DLSS update's entries the reader did not find whose file is gone and whose backup is there.</summary>
    public async Task<IReadOnlyList<GameRuntime>> MissingAsync(IReadOnlyList<RuntimeFile> found, CancellationToken cancellationToken)
    {
        HashSet<string> listed = [with(StringComparer.OrdinalIgnoreCase), .. found.Select(file => RecordPaths.Key(file.Path))];
        List<GameRuntime> missing = [];
        foreach (RecordEntry entry in Updates.Where(entry => !listed.Contains(RecordPaths.Key(entry.Path))))
        {
            if (await MissingAsync(entry, cancellationToken) is { } file)
            {
                missing.Add(file);
            }
        }

        return missing;
    }

    private RecordEntry? At(string path) =>
        _entries.FirstOrDefault(entry => string.Equals(RecordPaths.Key(entry.Path), path, StringComparison.OrdinalIgnoreCase));

    private async Task<GameRuntime?> MissingAsync(RecordEntry entry, CancellationToken cancellationToken)
    {
        if (RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is not { } family || entry.Original is not { } original)
        {
            return null;
        }

        string full = RecordPaths.Full(_game, entry.Path);
        return !File.Exists(full) && File.Exists(RecordPaths.BackupOf(full, original.Backup))
            ? new(family, RecordPaths.Key(entry.Path), full, "", RuntimeState.Missing, await OwnVersionAsync(full, entry, cancellationToken))
            : null;
    }

    // The game's own version, read from its backup; empty when unreadable.
    private static async Task<string> OwnVersionAsync(string full, RecordEntry entry, CancellationToken cancellationToken) =>
        entry.Original is { } original ? await RuntimeVersions.ReadX64Async(RecordPaths.BackupOf(full, original.Backup), cancellationToken) ?? "" : "";

    [LoggerMessage(Level = LogLevel.Information, Message = "The DLSS update entry {Path} names no runtime: it is not listed (the uninstall still handles it)")]
    private static partial void LogNotARuntime(ILogger logger, string path);
}
