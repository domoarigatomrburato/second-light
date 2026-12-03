using Microsoft.Extensions.Logging;
using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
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
public sealed record GameRuntimeStates(IReadOnlyList<GameRuntime> Files, bool SearchStoppedEarly)
{
    /// <summary>Whether the person marked the game "keep its own": update all leaves it out, and updating it by hand asks first.</summary>
    public bool Kept { get; init; }
}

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
    /// <summary>
    /// The runtimes of <paramref name="game"/>, its record read first, and whether it is among the games <paramref name="held"/>:
    /// the page's read of a game, and update all's.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GameRuntimeStates> ReadAsync(InstallRecords records, GameEntry game, IReadOnlySet<GameIdentity> held, ILogger logger, CancellationToken cancellationToken) =>
        await ReadAsync(game.Folder, game.RecordFolder, await records.FindAsync(game.RecordFolder, cancellationToken), logger, cancellationToken) with
        {
            Kept = held.Contains(GameIdentity.Of(game.Folder)),
        };

    /// <summary>The runtimes of the game in <paramref name="gameFolder"/>, read with <paramref name="recorded"/>, the record in <paramref name="installFolder"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GameRuntimeStates> ReadAsync(string gameFolder, string installFolder, RecordedInstall? recorded, ILogger logger, CancellationToken cancellationToken)
    {
        string game = RecordPaths.Folder(gameFolder);
        RecordedRuntimes entries = new(recorded, logger);
        GameRuntimeFiles found = await GameRuntimeFilesReader.ReadAsync(game, installFolder, entries.UpdatePaths, cancellationToken);
        List<GameRuntime> files = [];
        foreach (RuntimeFile file in found.Files)
        {
            if (await entries.StateOfAsync(file, cancellationToken) is { } state)
            {
                files.Add(state);
            }
        }

        files.AddRange(await entries.MissingAsync(found.Files, cancellationToken));
        return new([.. files.OrderBy(file => file.Family).ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)], found.SearchStoppedEarly);
    }
}

/// <summary>The record's side of a game's runtimes: the entries standing for files inside the game folder, by path.</summary>
internal sealed partial class RecordedRuntimes
{
    private readonly OwnedFiles _owned;
    private readonly (string Full, RecordEntry Entry)[] _updates;

    /// <param name="recorded">The folder's record.</param>
    /// <param name="logger">Where a DLSS update entry naming no runtime is said.</param>
    public RecordedRuntimes(RecordedInstall? recorded, ILogger logger)
    {
        _owned = new(recorded);
        _updates = [.. PlacedEntries.Of(_owned, recorded, RecordLayer.DlssUpdate).Where(at => at.Full is not null).Select(at => (at.Full!, at.Entry))];
        foreach ((_, RecordEntry entry) in _updates.Where(at => RuntimeFamilies.Of(Path.GetFileName(at.Entry.Path)) is null))
        {
            LogNotARuntime(logger, entry.Path);
        }
    }

    /// <summary>The paths of the DLSS update's entries, as recorded.</summary>
    public IReadOnlyList<string> UpdatePaths => [.. _updates.Select(at => at.Entry.Path)];

    /// <summary>The file found with its state; null for a DLSS 5 install's runtime placed where the game had none.</summary>
    public async Task<GameRuntime?> StateOfAsync(RuntimeFile file, CancellationToken cancellationToken)
    {
        RecordEntry? entry = _owned.EntryAt(file.FullPath);
        return entry switch
        {
            null => new(file.Family, file.Path, file.FullPath, file.Version, RuntimeState.Original, null),
            { Layer: RecordLayer.DlssUpdate } => new(file.Family, file.Path, file.FullPath, file.Version, RuntimeState.Updated, await OwnVersionAsync(entry, cancellationToken)),
            { Original: not null } => new(file.Family, file.Path, file.FullPath, file.Version, RuntimeState.Install, null),
            _ => null,
        };
    }

    /// <summary>The DLSS update's entries the reader did not find whose file is gone and whose backup is there.</summary>
    public async Task<IReadOnlyList<GameRuntime>> MissingAsync(IReadOnlyList<RuntimeFile> found, CancellationToken cancellationToken)
    {
        HashSet<string> listed = [with(RecordPaths.Comparer), .. found.Select(file => file.Path)];
        List<GameRuntime> missing = [];
        foreach ((string full, RecordEntry entry) in _updates.Where(at => !listed.Contains(at.Entry.Path)))
        {
            if (IsMissing(full, entry) is { } family)
            {
                missing.Add(new(family, RecordPaths.Key(entry.Path), full, "", RuntimeState.Missing, await OwnVersionAsync(entry, cancellationToken)));
            }
        }

        return missing;
    }

    // The runtime's family when the entry's file is gone and its backup is there; null otherwise.
    private RuntimeFamily? IsMissing(string full, RecordEntry entry) =>
        RuntimeFamilies.Of(Path.GetFileName(entry.Path)) is { } family && _owned.BackupOf(entry) is { } backup && !File.Exists(full) && File.Exists(backup) ? family : null;

    // The game's own version, read from its backup; empty when unreadable.
    private async Task<string> OwnVersionAsync(RecordEntry entry, CancellationToken cancellationToken) =>
        _owned.BackupOf(entry) is { } backup ? await Executable.X64VersionAsync(backup, cancellationToken) ?? "" : "";

    [LoggerMessage(Level = LogLevel.Information, Message = "The DLSS update entry {Path} names no runtime: it is not listed (the uninstall still handles it)")]
    private static partial void LogNotARuntime(ILogger logger, string path);
}
