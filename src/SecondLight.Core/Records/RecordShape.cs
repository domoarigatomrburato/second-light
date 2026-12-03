using System.Text.Json;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Platform;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Records;

/// <summary>
/// A parsed record checked for shape: every required field there and of its type, no list holding
/// null, format 1, and an install folder that ends the folder the record was found in. Entries,
/// created folders and config edits naming a place outside the game folder are dropped, and of two
/// naming one place the first is kept, each with a line in the log. Only what uninstall needs is
/// checked: the replay is kept as found, whatever it holds, for install to read.
/// </summary>
internal static partial class RecordShape
{
    /// <summary>
    /// The record the checked JSON <paramref name="json"/> holds, its unsafe items dropped, as found in <paramref name="folder"/>
    /// with the game folder it names; null when it is the wrong shape.
    /// </summary>
    public static RecordedInstall? Read(byte[] json, string folder, ILogger logger)
    {
        InstallRecord? record;
        try
        {
            record = JsonSerializer.Deserialize(UntrustedJson.Utf8(json).Span, RecordJsonContext.Default.InstallRecord);
        }
        catch (JsonException)
        {
            return null;
        }

        if (record is null || !IsWhole(record) || RecordPaths.GameFolderOf(folder, record.InstallFolder) is not { } gameFolder)
        {
            return null;
        }

        // The earlier install an open one replaces is held to the same rules, and lies at or below the same game folder.
        if (record.Previous is { } previous
            && (previous.Previous is not null
                || RecordPaths.GameFolderOf(folder, previous.InstallFolder) is not { } previousFolder
                || !PathParts.IsAtOrBelow(gameFolder, previousFolder)))
        {
            return null;
        }

        InstallRecord kept = Kept(record, folder, logger) with { Previous = record.Previous is { } earlier ? Kept(earlier, folder, logger) : null };
        return new RecordedInstall(StateOf(kept.State), kept.Game.Executables) { Record = kept, GameFolder = gameFolder };
    }

    private static InstallRecord Kept(InstallRecord record, string folder, ILogger logger) => record with
    {
        Entries = Safe(folder, logger, record.Entries, entry => entry.Path, EntryKey),
        CreatedFolders = Safe(folder, logger, record.CreatedFolders, created => created, RecordPaths.Key),
        ConfigEdits = Safe(folder, logger, record.ConfigEdits, edit => edit.File, edit => edit.Place),
        Releasing = record.Releasing is { } releasing ? releasing with { ConfigEdits = Safe(folder, logger, releasing.ConfigEdits, edit => edit.File, edit => edit.Place) } : null,
    };

    // A held entry names the held file beside its path, and a restored one the original put back: neither is the
    // entry standing for the file at the path, so each is a place of its own.
    private static string EntryKey(RecordEntry entry) => entry.State switch
    {
        EntryState.Held => RecordPaths.Key(entry.Path) + RecordNames.HeldSuffix,
        EntryState.Restored => RecordPaths.Key(entry.Path) + "\nrestored",
        _ => RecordPaths.Key(entry.Path),
    };

    private static InstallState StateOf(RecordState state) => state switch
    {
        RecordState.Installing => InstallState.Installing,
        RecordState.Installed => InstallState.Installed,
        _ => InstallState.Removing,
    };

    // A list holding null, or a record of another format, is the wrong shape: nothing in it can be trusted.
    private static bool IsWhole(InstallRecord record) =>
        record.FormatVersion == InstallRecords.Format
        && (record.Previous is null || IsWhole(record.Previous))
        && record.Game.Executables.All(name => name is not null)
        && record.Components.Values.All(version => version is not null)
        && AllPresent(record.Entries, record.ConfigEdits, record.Registrations, record.GraphicsPreferences)
        && EditsWhole(record)
        && record.Entries.All(entry => entry is null or { Superseded: null or >= 1 })
        && AllPresent(record.CreatedFolders, record.Notes, record.Warnings, record.Skipped);

    // Every config edit's dropped lines, its own and those it still releases.
    private static bool EditsWhole(InstallRecord record) => record.ConfigEdits.All(IsWhole) && IsWhole(record.Releasing);

    private static bool IsWhole(SharedRelease? releasing) =>
        releasing is null || (AllPresent(releasing.Registrations, releasing.GraphicsPreferences, releasing.ConfigEdits) && releasing.ConfigEdits.All(IsWhole));

    private static bool IsWhole(ConfigEdit? edit) => edit is null || (AllPresent(edit.DroppedLines) && IsWhole(edit.Earlier));

    private static bool AllPresent(params IEnumerable<IEnumerable<object?>> lists) =>
        lists.All(list => list.All(item => item is not null));

    [LoggerMessage(Level = LogLevel.Warning, Message = "The install record in {Folder} names {Path}, which is ignored: {Reason}")]
    private static partial void LogDropped(ILogger logger, string folder, string path, string reason);

    // The first of two items naming one place wins; an item outside the game folder is never followed.
    private static List<T> Safe<T>(string folder, ILogger logger, IReadOnlyList<T> items, Func<T, string> path, Func<T, string> key)
    {
        List<T> kept = [];
        HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (T item in items)
        {
            if (!RecordPaths.IsInside(path(item)))
            {
                LogDropped(logger, folder, path(item), "it is not a path inside the game folder");
            }
            else if (!seen.Add(key(item)))
            {
                LogDropped(logger, folder, path(item), "an earlier entry names the same path");
            }
            else
            {
                kept.Add(item);
            }
        }

        return kept;
    }
}
