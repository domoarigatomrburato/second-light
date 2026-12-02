using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Tests.Install;

/// <summary>Install records as tests write them: an installed record, entries of ours and swapped ones, planted on disk in the record's own format.</summary>
internal static class Recorded
{
    /// <summary>A placeholder for what was written, where a test does not hash the file.</summary>
    public static FileFacts Unhashed { get; } = new(new string('0', 64), 0);

    /// <summary>A record in state <see cref="RecordState.Installed"/>, for <c>Game.exe</c> on the native route.</summary>
    /// <param name="installFolder">The install folder relative to the game folder; empty when they are one.</param>
    /// <param name="entries">The entries.</param>
    public static InstallRecord Install(string installFolder = "", params IEnumerable<RecordEntry> entries) => Replay().Onto(new(
        InstallRecords.Format,
        "1.0.0-test",
        RecordState.Installed,
        installFolder,
        new RecordedGame(["Game.exe"]),
        new Dictionary<string, string>(),
        [.. entries],
        [],
        [],
        [],
        [],
        [],
        [],
        []));

    /// <summary>The replay of an install of <paramref name="route"/> with <paramref name="choices"/> (the defaults when null), for a 64-bit DirectX 12 Steam game.</summary>
    public static InstallReplay Replay(RouteId route = RouteId.Native, RouteSettings? choices = null) =>
        new(route, choices ?? RouteSettings.Default, Bitness.Bits64, GraphicsApi.DX12, GameSource.Steam);

    /// <summary>A component the tool wrote over nothing of the game's.</summary>
    public static RecordEntry Ours(string path, FileFacts? written = null) => new(path, EntryClass.Component, EntryState.Written, written ?? Unhashed, null);

    /// <summary>A component the tool wrote over the game's own file, which it backed up beside it.</summary>
    public static RecordEntry Swapped(string path, FileFacts? original = null, FileFacts? written = null) =>
        Ours(path, written) with { Original = new OriginalFile(original ?? Unhashed, FileAttributes.Normal, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), BackupKind.Backup) };

    /// <summary>Writes <paramref name="record"/> as the record in <paramref name="installFolder"/>, as the writer would.</summary>
    public static void Plant(string installFolder, InstallRecord record) =>
        TestFiles.Plant(Path.Join(installFolder, RecordNames.InstallRecord), JsonSerializer.Serialize(record, RecordJsonContext.Default.InstallRecord));

    /// <summary>The reader, logging to <paramref name="logger"/> when given.</summary>
    public static InstallRecords Reader(ILogger<InstallRecords>? logger = null) => new(logger ?? NullLogger<InstallRecords>.Instance, new FakeTimeProvider());

    /// <summary>The replay of the record in <paramref name="folder"/> as install reads it; null with no record or its replay unknown.</summary>
    public static async Task<InstallReplay?> ReplayAsync(string folder, CancellationToken cancellationToken) =>
        (await FindAsync(folder, cancellationToken))?.Record.Replay();

    /// <summary>What the reader finds in <paramref name="folder"/>.</summary>
    public static Task<RecordedInstall?> FindAsync(string folder, CancellationToken cancellationToken) => Reader().FindAsync(folder, cancellationToken);
}

/// <summary>
/// A record's replay as tests read and damage it: read through install's own reading of it, its five values found by one key
/// each, and one edit that leaves it unknown.
/// </summary>
internal static class RecordReplays
{
    /// <summary>The keys of the replay's values in the record's JSON: the route, the choices, and the game's bitness, API and kind.</summary>
    public static IReadOnlyList<string> Keys { get; } = ["route", "choices", "game.bitness", "game.api", "game.kind"];

    /// <summary>The object holding <paramref name="key"/> in <paramref name="record"/>'s JSON (the record, or its game), and the name it is under.</summary>
    public static (JsonObject Holder, string Name) At(JsonObject record, string key) =>
        key.StartsWith("game.", StringComparison.Ordinal) ? (record["game"]!.AsObject(), key["game.".Length..]) : (record, key);

    /// <summary>Edits a record's JSON as a later build may leave it: a route and a setting's value this version does not know.</summary>
    public static void Unknown(JsonObject record)
    {
        record["route"] = "warp";
        record["choices"]!["motionProvider"] = "warp-drive";
    }

    /// <summary>Edits a record's JSON with every value of its replay written as JSON null.</summary>
    public static void Nulled(JsonObject record)
    {
        foreach (string key in Keys)
        {
            (JsonObject holder, string name) = At(record, key);
            holder[name] = null;
        }
    }

    /// <summary><paramref name="record"/> with its replay unknown, as <see cref="Unknown"/> edits it; its earlier install's is kept.</summary>
    public static InstallRecord WithUnknownReplay(this InstallRecord record)
    {
        JsonObject json = JsonSerializer.SerializeToNode(record, RecordJsonContext.Default.InstallRecord)!.AsObject();
        Unknown(json);
        return json.Deserialize(RecordJsonContext.Default.InstallRecord)!;
    }

    /// <summary>Checks <paramref name="actual"/>'s replay holds the same JSON values as <paramref name="expected"/>'s: what a record keeps of a replay it cannot read.</summary>
    public static void AssertSame(InstallRecord expected, InstallRecord actual)
    {
        JsonObject one = JsonSerializer.SerializeToNode(expected, RecordJsonContext.Default.InstallRecord)!.AsObject();
        JsonObject other = JsonSerializer.SerializeToNode(actual, RecordJsonContext.Default.InstallRecord)!.AsObject();
        foreach (string key in Keys)
        {
            (JsonObject expectedHolder, string name) = At(one, key);
            (JsonObject actualHolder, _) = At(other, key);
            Assert.IsTrue(JsonNode.DeepEquals(expectedHolder[name], actualHolder[name]), $"{key}: {expectedHolder[name]?.ToJsonString()} read as {actualHolder[name]?.ToJsonString()}");
        }
    }

    /// <summary>The replay of <paramref name="record"/> as install reads it; null when it is unknown.</summary>
    public static InstallReplay? Replay(this InstallRecord? record) => record is null ? null : InstallReplay.Read(record).Known;

    /// <summary>The route of <paramref name="record"/>'s replay; null when its replay is unknown.</summary>
    public static RouteId? RouteOf(this InstallRecord? record) => record.Replay()?.Route;
}
