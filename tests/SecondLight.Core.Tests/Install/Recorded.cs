using System.Text.Json;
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

/// <summary>A record's replay as tests set and read it: through install's own reading and writing of it.</summary>
internal static class RecordReplays
{
    /// <summary><paramref name="record"/> with its replay's route written as <paramref name="route"/>.</summary>
    public static InstallRecord WithRoute(this InstallRecord record, RouteId route) =>
        record with { Route = JsonSerializer.SerializeToElement(route, InstallJsonContext.Default.RouteId) };

    /// <summary><paramref name="record"/> with its replay's choices written as <paramref name="choices"/>.</summary>
    public static InstallRecord WithChoices(this InstallRecord record, RouteSettings choices) =>
        record with { Choices = JsonSerializer.SerializeToElement(choices, InstallJsonContext.Default.RouteSettings) };

    /// <summary><paramref name="record"/> with its replay's route one this version does not know (<c>"warp"</c>), as a later build may write it.</summary>
    public static InstallRecord WithUnknownRoute(this InstallRecord record)
    {
        using var warp = JsonDocument.Parse("\"warp\"");
        return record with { Route = warp.RootElement.Clone() };
    }

    /// <summary>The replay of <paramref name="record"/> as install reads it; null when it is unknown.</summary>
    public static InstallReplay? Replay(this InstallRecord? record) =>
        record is null ? null : InstallReplay.Read(record, "", NullLogger.Instance).Known;

    /// <summary>The route of <paramref name="record"/>'s replay; null when its replay is unknown.</summary>
    public static RouteId? RouteOf(this InstallRecord? record) => record.Replay()?.Route;
}
