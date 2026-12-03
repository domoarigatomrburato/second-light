using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>What install's reader answers for the folder's record (diagnosis.md, "What the diagnosis reads from the install record").</summary>
internal enum RecordAnswer
{
    /// <summary>The folder has no record.</summary>
    None,

    /// <summary>An install started and did not finish.</summary>
    Installing,

    /// <summary>The install finished.</summary>
    Installed,

    /// <summary>An uninstall started and did not finish.</summary>
    Removing,

    /// <summary>A record is there and cannot be read; its reason is beside it.</summary>
    Unreadable,
}

/// <summary>A file the record lists as placed, and whether it is there.</summary>
/// <param name="Entry">The record's entry, its path relative to the game folder.</param>
/// <param name="Present">Whether a file is at its path.</param>
internal sealed record RecordedFile(RecordEntry Entry, bool Present);

/// <summary>The folder's evidence: the record, the failure note, the recorded files, our markers and the route the files say.</summary>
/// <param name="Answer">What install's reader answers for the record.</param>
/// <param name="Recorded">The record as read; null when there is none.</param>
/// <param name="HoldsDlss5">Whether the record holds a DLSS 5 install; a record of the DLSS update's entries alone does not.</param>
/// <param name="FailureNote">Why the last install or uninstall of the folder stopped, from the per-game state; null when none.</param>
/// <param name="Files">The files the record lists as placed, each with whether it is there; none without a readable record.</param>
/// <param name="Markers">Our marker files in the folder (<c>install.nothing</c>'s list), relative to it.</param>
/// <param name="RouteOffFiles">The route the folder's files say (ladder 1.2's order); null when they say none.</param>
internal sealed record FolderEvidence(
    RecordAnswer Answer,
    RecordedInstall? Recorded,
    bool HoldsDlss5,
    FailureNote? FailureNote,
    IReadOnlyList<RecordedFile> Files,
    IReadOnlyList<string> Markers,
    RouteId? RouteOffFiles);

/// <summary>Reads a folder's evidence (diagnosis.md, "The order evidence is weighed in", step 1).</summary>
internal static class FolderReader
{
    private const string Dlssnr = "nvngx_dlssnr.dll";

    // Files only this tool puts beside a game (install.nothing's list), in the order they are reported.
    private static readonly string[] _markers =
        ["dlss5-feed.addon64", "dlss5-feed.addon32", "dlss5-bridge.addon64", "renodx-dlss5.addon64", "dlss5-feed.log", "OptiScaler.ini", Dlssnr];

    // The route each set of files says, most exclusive first (ladder 1.2); Remix, found by its runtime, comes second.
    private static readonly (RouteId Route, string[] Files)[] _routeFiles =
    [
        (RouteId.Bridge, ["dlss5-bridge.addon64"]),
        (RouteId.Upstream, ["nvngx.dll.addon64"]),
        (RouteId.Feeder, ["dlss5-feed.addon64", "dlss5-feed.addon32", "dlss5-feed-helper.addon64", "dlss5-feed.log"]),
        (RouteId.Standalone, ["standalone-dlssnr.addon64"]),
        (RouteId.Uplift, ["gitc-uplift.addon64", "gitc-uplift.addon32"]),
        (RouteId.Renodx, ["renodx-dlss.addon64"]),
        (RouteId.Native, ["renodx-dlss5.addon64"]),
    ];

    /// <summary>The evidence of the install folder <paramref name="folder"/>: its record through <paramref name="records"/>, its note from <paramref name="store"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<EvidenceReading<FolderEvidence>> ReadAsync(string folder, IInstallRecords records, GameStateStore store, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(store);
        RecordedInstall? recorded;
        try
        {
            recorded = await records.FindAsync(folder, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new(null, e);
        }

        return EvidenceReading.Of(() => Of(folder, recorded, FailureNotes.Read(store, GameIdentity.Of(folder)), cancellationToken));
    }

    /// <summary>The evidence of <paramref name="folder"/> with its record and note already read.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static FolderEvidence Of(string folder, RecordedInstall? recorded, FailureNote? note, CancellationToken cancellationToken)
    {
        string? remix = RemixRuntime.Find([folder], new SharedListings(), cancellationToken);
        return new(
            Answer(recorded),
            recorded,
            recorded?.Record is { } record && InstallReplay.HoldsDlss5(record),
            note,
            [.. new OwnedFiles(recorded).Entries.Select(pair => new RecordedFile(pair.Entry, DrivePaths.IsFile(pair.Full)))],
            Markers(folder, remix),
            RouteOffFiles(folder, remix));
    }

    /// <summary>What <paramref name="recorded"/>, install's reader's answer, says of the record.</summary>
    public static RecordAnswer Answer(RecordedInstall? recorded) => recorded?.State switch
    {
        null => RecordAnswer.None,
        InstallState.Installing => RecordAnswer.Installing,
        InstallState.Installed => RecordAnswer.Installed,
        InstallState.Removing => RecordAnswer.Removing,
        _ => RecordAnswer.Unreadable,
    };

    // Our markers in the folder; on Remix, nvngx_dlssnr.dll inside the runtime, which an install of ours puts there.
    private static string[] Markers(string folder, string? remix)
    {
        IEnumerable<string> beside = _markers.Where(name => DrivePaths.IsFile(Path.Join(folder, name)));
        return remix is not null && DrivePaths.IsFile(Path.Join(remix, Dlssnr))
            ? [.. beside, Path.GetRelativePath(folder, Path.Join(remix, Dlssnr))]
            : [.. beside];
    }

    // OptiScaler's files, then a Remix runtime, then each route's add-ons in turn.
    private static RouteId? RouteOffFiles(string folder, string? remix)
    {
        if (DrivePaths.IsFile(Path.Join(folder, "OptiScaler.ini")) || DrivePaths.IsFile(Path.Join(folder, OptiScalerLog.FileName)))
        {
            return RouteId.OptiScaler;
        }

        if (remix is not null)
        {
            return RouteId.Remix;
        }

        return _routeFiles.FirstOrDefault(route => route.Files.Any(name => DrivePaths.IsFile(Path.Join(folder, name)))) is { Files: not null } found ? found.Route : null;
    }
}
