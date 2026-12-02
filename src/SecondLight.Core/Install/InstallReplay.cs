using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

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
    // Each record read is read into types once, so an unknown replay is logged once whoever asks.
    private static readonly ConditionalWeakTable<InstallRecord, ReplayRead> _reads = [];

    /// <summary>The replay of the install <paramref name="header"/> describes.</summary>
    public static InstallReplay Of(PlanHeader header) => new(header.Route, header.Choices, header.Game.Bitness, header.Game.Api, header.Game.Kind);

    /// <summary>
    /// The replay of the record <paramref name="recorded"/> holds; null when there is no record, it cannot be read, or its replay
    /// is unknown (logged once, with the reason).
    /// </summary>
    public static InstallReplay? Known(RecordedInstall? recorded, ILogger logger) =>
        recorded is { Record: { } record } ? Read(record, recorded.GameFolder ?? "", logger).Known : null;

    /// <summary>
    /// <paramref name="record"/>'s replay typed, or unknown with the reason when any of its values is missing, of the wrong type,
    /// names a route or a value this version does not know, or its choices are not valid; an unknown replay is logged once, as
    /// found in <paramref name="folder"/>.
    /// </summary>
    public static ReplayRead Read(InstallRecord record, string folder, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _reads.GetValue(record, read => ReplayLog.Logged(Parse(read), folder, logger));
    }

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

    // Every value read, each failure said; the replay is known only when all five read and the choices are valid.
    private static ReplayRead Parse(InstallRecord record)
    {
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

    private static bool TryRead<T>(JsonElement? found, JsonTypeInfo<T> info, string name, List<string> why, out T value)
    {
        value = default!;
        if (found is not { ValueKind: not JsonValueKind.Null } element)
        {
            why.Add($"the record holds nothing for {name}");
            return false;
        }

        try
        {
            // A value that is not JSON null never reads as null: the context checks every non-nullable value.
            value = element.Deserialize(info)!;
            return true;
        }
        catch (JsonException unknown)
        {
            why.Add($"{name} cannot be read ({unknown.Message})");
            return false;
        }
    }
}

/// <summary>A record's replay as install reads it: typed, or unknown with the reason.</summary>
/// <param name="Known">The replay typed; null when it is unknown.</param>
/// <param name="Unknown">Why it is unknown; null when it is known.</param>
internal sealed record ReplayRead(InstallReplay? Known, string? Unknown);

/// <summary>The log line of a replay that does not read.</summary>
internal static partial class ReplayLog
{
    /// <summary><paramref name="read"/>, logged when it is unknown.</summary>
    public static ReplayRead Logged(ReplayRead read, string folder, ILogger logger)
    {
        if (read.Unknown is { } reason)
        {
            LogUnknown(logger, folder, reason);
        }

        return read;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The install record in {Folder} holds a replay this version cannot read ({Reason}): it uninstalls exactly, and an install over it is refused")]
    private static partial void LogUnknown(ILogger logger, string folder, string reason);
}
