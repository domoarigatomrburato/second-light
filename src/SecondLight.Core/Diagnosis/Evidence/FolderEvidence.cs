using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.State;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A file the record lists as placed, and whether it is there.</summary>
/// <param name="Entry">The record's entry, its path relative to the game folder.</param>
/// <param name="Presence">Whether a file is at its path; unknown when the drive cannot say, never gone then.</param>
internal sealed record RecordedFile(RecordEntry Entry, FilePresence Presence);

/// <summary>The folder's evidence: the record, the failure note, the recorded files, our markers and the route the files say.</summary>
/// <param name="Recorded">The record as install's reader answers it (<c>State</c>: installing, installed, removing, unreadable); null when the folder has none.</param>
/// <param name="FailureNote">Why the last install or uninstall of the folder stopped, from the per-game state; null when none.</param>
/// <param name="Files">The files the record lists as placed, each with whether it is there; none without a readable record.</param>
/// <param name="Markers">Our marker files in the folder (<c>install.nothing</c>'s list), relative to it.</param>
/// <param name="RouteOffFiles">The route the folder's files say (ladder 1.2's order); null when they say none.</param>
/// <param name="RemixRuntime">The <c>.trex</c> runtime found under the folder, whose log the Remix reader reads; null when there is none.</param>
/// <param name="Listed">
/// Whether the folder could be listed and the runtime's model checked: when not, <paramref name="Markers"/> and
/// <paramref name="RouteOffFiles"/> hold only what could be seen, and an empty or null one says nothing, not none.
/// </param>
internal sealed record FolderEvidence(
    RecordedInstall? Recorded,
    FailureNote? FailureNote,
    IReadOnlyList<RecordedFile> Files,
    IReadOnlyList<string> Markers,
    RouteId? RouteOffFiles,
    string? RemixRuntime,
    bool Listed)
{
    /// <summary>Whether the record holds a DLSS 5 install; a record of the DLSS update's entries alone does not.</summary>
    public bool HoldsDlss5 => Recorded?.Record is { } record && InstallReplay.HoldsDlss5(record);
}

/// <summary>Reads a folder's evidence (diagnosis.md, "The order evidence is weighed in", step 1).</summary>
internal static class FolderReader
{
    /// <summary>Files only this tool puts beside a game (install.nothing's list), in the order they are reported.</summary>
    internal static IReadOnlyList<string> MarkerNames { get; } =
    [
        FeederRelease.Addon64, FeederRelease.Addon32, KnownFiles.BridgeAddon, KnownFiles.RenodxAddon, FeedLog.FileName, KnownFiles.OptiScalerIni,
        KnownFiles.NeuralRendering,
    ];

    // The route each set of files says, most exclusive first (ladder 1.2); Remix, found by its runtime, comes second.
    private static readonly (RouteId Route, string[] Files)[] _routeFiles =
    [
        (RouteId.Bridge, [KnownFiles.BridgeAddon]),
        (RouteId.Upstream, [ReleaseComponents.UpstreamAsset]),
        (RouteId.Feeder, [FeederRelease.Addon64, FeederRelease.Addon32, FeederRelease.HelperAddon, FeedLog.FileName]),
        (RouteId.Standalone, [StandaloneComponent.StandaloneAddon]),
        (RouteId.Uplift, [ListedComponents.UpliftAddon64, ListedComponents.UpliftAddon32]),
        (RouteId.Renodx, [KnownFiles.ShortFuseAddon]),
        (RouteId.Native, [KnownFiles.RenodxAddon]),
    ];

    /// <summary>
    /// The evidence of the install folder <paramref name="folder"/>: its record through <paramref name="records"/>, its note from
    /// <paramref name="store"/>, its Remix runtime searched through <paramref name="listings"/>, the listings the game's other
    /// readers share.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static Task<EvidenceReading<FolderEvidence>> ReadAsync(
        string folder, IInstallRecords records, GameStateStore store, SharedListings listings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(store);
        return EvidenceReading.OfAsync(async () =>
            Of(folder, await records.FindAsync(folder, cancellationToken), FailureNotes.Read(store, GameIdentity.Of(folder)), listings, cancellationToken));
    }

    /// <summary>The evidence of <paramref name="folder"/> with its record and note already read.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static FolderEvidence Of(string folder, RecordedInstall? recorded, FailureNote? note, SharedListings listings, CancellationToken cancellationToken)
    {
        string? remix = RemixRuntime.Find([folder], listings, cancellationToken);
        IReadOnlyList<string>? files = DrivePaths.ListedFiles(folder);
        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase), .. (files ?? []).Select(PathParts.FileName)];
        (string? model, bool modelKnown) = RemixModel(remix);
        return new(
            recorded, note, Placed(recorded), Markers(folder, names, model), RouteOffFiles(names, remix), remix, files is not null && modelKnown);
    }

    // On Remix, nvngx_dlssnr.dll inside the runtime, which an install of ours puts there: its path when it is there, and whether that could be told.
    private static (string? Model, bool Known) RemixModel(string? remix)
    {
        if (remix is null)
        {
            return (null, true);
        }

        string model = Path.Join(remix, KnownFiles.NeuralRendering);
        FilePresence presence = DrivePaths.PresenceOf(model);
        return (presence == FilePresence.Present ? model : null, presence != FilePresence.Unknown);
    }

    // Our markers in the folder, and the Remix model when it is there.
    private static string[] Markers(string folder, HashSet<string> names, string? model) =>
        model is null ? [.. MarkerNames.Where(names.Contains)] : [.. MarkerNames.Where(names.Contains), Path.GetRelativePath(folder, model)];

    // The files the record lists as placed, each with whether it is there.
    private static RecordedFile[] Placed(RecordedInstall? recorded) =>
        [.. new OwnedFiles(recorded).Entries.Select(pair => new RecordedFile(pair.Entry, DrivePaths.PresenceOf(pair.Full)))];

    /// <summary>The route the folder's file names say: OptiScaler's files, then a Remix runtime, then each route's add-ons in turn.</summary>
    internal static RouteId? RouteOffFiles(HashSet<string> names, string? remix)
    {
        if (names.Contains(KnownFiles.OptiScalerIni) || names.Contains(OptiScalerLog.FileName))
        {
            return RouteId.OptiScaler;
        }

        if (remix is not null)
        {
            return RouteId.Remix;
        }

        return _routeFiles.FirstOrDefault(route => route.Files.Any(names.Contains)) is { Files: not null } found ? found.Route : null;
    }
}
