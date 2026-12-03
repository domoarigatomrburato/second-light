using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// An install record's replay, typed: what repeating the install needs (install.md, "Reading it"). The one place the replay's
/// JSON values become a route, settings and the game's facts, and the one place a new record's replay is written from them,
/// through install's own JSON context. The record itself keeps the replay as JSON it does not interpret.
/// </summary>
/// <param name="Route">The route installed.</param>
/// <param name="Choices">The person's settings the install read: every choice needed to repeat it.</param>
/// <param name="Bitness">The game's architecture.</param>
/// <param name="Api">The graphics API installed for.</param>
/// <param name="Kind">Where the game came from: a store, an emulator, a folder added by hand.</param>
internal sealed record InstallReplay(RouteId Route, RouteSettings Choices, Bitness Bitness, GraphicsApi Api, GameSource Kind)
{
    // Each record read is decoded once, whoever asks.
    private static readonly ConditionalWeakTable<InstallRecord, ReplayRead> _reads = [];

    /// <summary>
    /// <paramref name="record"/>'s replay typed; none when all five of its values are absent from the file (a record with no DLSS 5
    /// install: the DLSS update alone wrote it); or unknown with the reason when some are absent and others present, any is null
    /// or of the wrong type, names a route or a value this version does not know, or its choices are not valid. Logs nothing.
    /// </summary>
    public static ReplayRead Read(InstallRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _reads.GetValue(record, Decode);
    }

    /// <summary>
    /// Whether <paramref name="recorded"/> is an installed record whose replay does not read: installed, route unknown. It
    /// uninstalls exactly; an install over it is refused, and the version check cannot compare it.
    /// </summary>
    public static bool IsUnknown(RecordedInstall? recorded) =>
        recorded is { State: InstallState.Installed, Record: { } record } && Read(record).Unknown is not null;

    /// <summary>
    /// Whether <paramref name="recorded"/> holds a DLSS 5 install: an installed record whose replay is known or unknown, not one
    /// the DLSS update alone wrote (install.md, "A record with no DLSS 5 install").
    /// </summary>
    public static bool HoldsDlss5(RecordedInstall? recorded) =>
        recorded is { State: InstallState.Installed, Record: { } record } && HoldsDlss5(record);

    /// <summary>Whether <paramref name="record"/> holds a DLSS 5 install: its replay is present, known or unknown.</summary>
    public static bool HoldsDlss5(InstallRecord record) => !Read(record).None;

    /// <summary>
    /// Whether <paramref name="record"/> holds any part of a DLSS 5 install, finished or still to release: a replay value, a change
    /// outside its files (its own or one it still releases), a release still to finish, or a folder it created. A record the DLSS
    /// update alone wrote holds none.
    /// </summary>
    public static bool HoldsDlss5Parts(InstallRecord record) =>
        HoldsDlss5(record) || OutsideChanges.Carries(record) || record.Releasing is not null || record.CreatedFolders.Count > 0;

    /// <summary>Whether <paramref name="record"/> holds any entry of the DLSS update.</summary>
    public static bool HoldsUpdateEntries(InstallRecord record) => record.Entries.Any(entry => entry.Layer == RecordLayer.DlssUpdate);

    /// <summary>
    /// Why the install an install would go over has its replay unknown: the folder's installed record, or the earlier install an
    /// open one rolls back to; null when it reads or there is none.
    /// </summary>
    public static string? UnknownBeneath(RecordedInstall? recorded) => recorded switch
    {
        { State: InstallState.Installed, Record: { } record } => Read(record).Unknown,
        { State: InstallState.Installing, Record.Previous: { } previous } => Read(previous).Unknown,
        _ => null,
    };

    /// <summary>Logs why the install <paramref name="recorded"/> in <paramref name="installFolder"/> stands for has its replay unknown, and what that stops.</summary>
    public static void LogUnknown(ILogger logger, string installFolder, RecordedInstall? recorded, string stopped) =>
        ReplayLines.LogUnknown(logger, installFolder, UnknownBeneath(recorded) ?? "", stopped);

    /// <summary><paramref name="record"/> with this replay written into it, as a new record is written.</summary>
    public InstallRecord Onto(InstallRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record with
        {
            Route = JsonSerializer.SerializeToElement(Route, InstallJsonContext.Default.RouteId),
            Choices = JsonSerializer.SerializeToElement(Choices, InstallJsonContext.Default.RouteSettings),
            Game = record.Game with
            {
                Bitness = JsonSerializer.SerializeToElement(Bitness, InstallJsonContext.Default.Bitness),
                Api = JsonSerializer.SerializeToElement(Api, InstallJsonContext.Default.GraphicsApi),
                Kind = JsonSerializer.SerializeToElement(Kind, InstallJsonContext.Default.GameSource),
            },
        };
    }

    // Every value read, each failure said; the replay is known only when all five read and the choices are valid, and none when
    // the file holds none of them.
    private static ReplayRead Decode(InstallRecord record)
    {
        if (record is { Route: null, Choices: null, Game: { Bitness: null, Api: null, Kind: null } })
        {
            return new(null, null);
        }

        List<string> why = [];
        bool read = TryRead(record.Route, InstallJsonContext.Default.RouteId, "the route", why, out RouteId route)
            & TryRead(record.Choices, InstallJsonContext.Default.RouteSettings, "the choices", why, out RouteSettings? choices)
            & TryRead(record.Game.Bitness, InstallJsonContext.Default.Bitness, "the game's bitness", why, out Bitness bitness)
            & TryRead(record.Game.Api, InstallJsonContext.Default.GraphicsApi, "the game's API", why, out GraphicsApi api)
            & TryRead(record.Game.Kind, InstallJsonContext.Default.GameSource, "the game's kind", why, out GameSource kind);
        if (read && !choices!.IsValid)
        {
            why.Add("the choices are not valid settings");
            read = false;
        }

        return read ? new(new(route, choices!, bitness, api, kind), null) : new(null, string.Join("; ", why));
    }

    // A value that is not JSON null never reads as null: the context checks every non-nullable value.
    private static bool TryRead<T>(JsonElement? found, JsonTypeInfo<T> info, string name, List<string> why, out T value)
    {
        value = default!;
        if (found is not { ValueKind: not JsonValueKind.Null } element)
        {
            why.Add($"the record holds nothing for {name}");
            return false;
        }

        value = UntrustedJson.Read(() => element.Deserialize(info), out string? problem)!;
        if (problem is not null)
        {
            why.Add($"{name} cannot be read ({problem})");
        }

        return problem is null;
    }
}

/// <summary>A record's replay as install reads it: typed, none (no DLSS 5 install), or unknown with the reason.</summary>
/// <param name="Known">The replay typed; null when it is none or unknown.</param>
/// <param name="Unknown">Why it is unknown; null when it is known or none.</param>
internal sealed record ReplayRead(InstallReplay? Known, string? Unknown)
{
    /// <summary>Whether the record holds no replay at all: none of its five values, as the DLSS update alone writes it.</summary>
    public bool None => Known is null && Unknown is null;
}

/// <summary>The log line of an installed record whose replay does not read (a class of its own: the logging generator fails with CS8785 on a partial record).</summary>
internal static partial class ReplayLines
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The install record in {Folder} was set up with a route or settings this version no longer knows ({Reason}): {Stopped}")]
    public static partial void LogUnknown(ILogger logger, string folder, string reason, string stopped);
}
