using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>
/// "Check versions" (components.md, "The staleness check"): for each game set up earlier, the versions its record lists
/// against what installing again on the same route with the same choices would take now, and the files it lists against the
/// folder. It only reports: it writes nothing, and downloads nothing.
/// </summary>
/// <param name="records">Reads each game's record.</param>
/// <param name="run">The job's view of the sources, which every game of one check shares.</param>
/// <param name="logger">Where a component that could not be resolved, or a folder that could not be read, is logged.</param>
internal sealed class VersionCheck(IInstallRecords records, ComponentRun run, ILogger logger)
{
    /// <summary>
    /// Each of <paramref name="games"/> checked, in order; a component asked for by several games with the same inputs is
    /// resolved once. Files are hashed on the calling thread: call it from a background thread.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<IReadOnlyList<GameVersions>> CheckAsync(IReadOnlyList<VersionCheckRequest> games, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        RecordedVersions versions = new(new(run, cancellationToken), logger);
        List<GameVersions> checks = [];
        foreach (VersionCheckRequest game in games)
        {
            checks.Add(await GameAsync(game, versions, cancellationToken));
        }

        return checks;
    }

    // One game: nothing compared unless its record is read and installed; its sources asked while its files are hashed.
    private async Task<GameVersions> GameAsync(VersionCheckRequest game, RecordedVersions versions, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await records.FindAsync(game.InstallFolder, cancellationToken);
        VersionCheckOutcome outcome = OutcomeOf(recorded);
        if (outcome == VersionCheckOutcome.ReplayUnknown)
        {
            InstallReplay.LogUnknown(logger, game.InstallFolder, recorded, "check versions cannot compare it");
        }

        if (outcome != VersionCheckOutcome.Checked || recorded is not { Record: { } record, GameFolder: { } gameFolder })
        {
            return new(game.InstallFolder, outcome, [], []);
        }

        InstallReplay replay = InstallReplay.Read(record).Known!;

        // Both observed whichever fails first, so no comparison keeps asking the sources unwatched after a cancellation.
        Task<IReadOnlyList<CheckedComponent>> comparing = versions.CompareAsync(record, replay, game.Facts);
        Task<IReadOnlyList<FolderLine>> files = FolderLines.OfAsync(recorded, record, gameFolder, logger, cancellationToken);
        await Task.WhenAll(comparing, files);
        return new(game.InstallFolder, VersionCheckOutcome.Checked, await comparing, await files);
    }

    // Whether a record is compared, and why not: none (or one holding no DLSS 5 install: no route to compare), unreadable, an open transaction, or installed with a route or settings
    // that no longer read, so what installing again would take cannot be said.
    private static VersionCheckOutcome OutcomeOf(RecordedInstall? recorded) => recorded?.State switch
    {
        null => VersionCheckOutcome.NoRecord,
        InstallState.Unreadable => VersionCheckOutcome.Unreadable,
        InstallState.Installed when !InstallReplay.HoldsDlss5(recorded) => VersionCheckOutcome.NoRecord,
        InstallState.Installed => InstallReplay.IsUnknown(recorded) ? VersionCheckOutcome.ReplayUnknown : VersionCheckOutcome.Checked,
        _ => VersionCheckOutcome.Interrupted,
    };
}

/// <summary>A record's component versions against what installing again would take, every game of one check sharing the sources' answers.</summary>
/// <param name="answers">The sources' answers for the check.</param>
/// <param name="logger">Where a component that could not be resolved is logged.</param>
internal sealed partial class RecordedVersions(SourceAnswers answers, ILogger logger)
{
    /// <summary>
    /// Each component <paramref name="record"/> lists, in its order, against its route and choices (<paramref name="replay"/>) on
    /// the game as <paramref name="facts"/> read it today; one installing again would not take is not compared.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<IReadOnlyList<CheckedComponent>> CompareAsync(InstallRecord record, InstallReplay replay, RouteFacts facts)
    {
        var again = GatherRequest.Again(replay, facts);
        IReadOnlyList<string> installed = again.Components;
        ComponentResolution resolution = new(answers, again);
        List<CheckedComponent> components = [];
        foreach ((string id, string label) in record.Components)
        {
            ComponentVersion recorded = new(label);
            components.Add(installed.Contains(id, StringComparer.Ordinal) && recorded.IsComparable
                ? await ComponentAsync(id, recorded, resolution)
                : new(id, label, null, ComponentStanding.NotCompared, null));
        }

        return components;
    }

    // One recorded component against what installing again would take.
    private async Task<CheckedComponent> ComponentAsync(string id, ComponentVersion recorded, ComponentResolution resolution)
    {
        string label = recorded.Label;
        ResolvedComponent? resolved = await ResolveAsync(id, resolution);
        if (resolved is not { Label: { } current })
        {
            // Unresolved, or a component that names no version (the card's build, the person's own files).
            return new(id, label, null, resolved is null ? ComponentStanding.Unresolved : ComponentStanding.NotCompared, null);
        }

        // A build the gather falls back to when the one picked cannot be fetched is what installing again would leave too.
        if (resolved.Fallbacks.Contains(label, StringComparer.Ordinal))
        {
            return new(id, label, label, ComponentStanding.Current, null);
        }

        ComponentStanding standing = recorded.CompareTo(new(current)) switch
        {
            VersionOrder.Older => ComponentStanding.Behind,
            VersionOrder.Same => ComponentStanding.Current,

            // Newer than installing again would take (a pin that now applies) is a different build, never behind.
            VersionOrder.Newer or VersionOrder.Different => ComponentStanding.Different,
            _ => ComponentStanding.NotCompared,
        };
        return standing == ComponentStanding.NotCompared
            ? new(id, label, null, standing, null)
            : new(id, label, current, standing, NoteOf(id, recorded, current, resolution.Read.Feeder));
    }

    // The component as installing again resolves it; null, logged, when its source cannot say.
    private async Task<ResolvedComponent?> ResolveAsync(string id, ComponentResolution resolution)
    {
        string? why;
        try
        {
            ResolvedComponent resolved = await resolution.ResolveAsync(id);
            if (resolved.Unresolved is null)
            {
                return resolved;
            }

            why = resolved.Unresolved;
        }
        catch (Exception failure) when (ComponentFailures.IsSourceFailure(failure))
        {
            why = failure.Message;
        }

        if (logger.IsEnabled(LogLevel.Warning))
        {
            LogUnresolved(logger, id, why);
        }

        return null;
    }

    // A feeder installed as "newest release" while that pick could land on a test build: the pick no longer does.
    private static string? NoteOf(string id, ComponentVersion recorded, string current, FeederChoice feeder) =>
        id == ComponentIds.Feeder
        && feeder == FeederChoice.NewestRelease
        && recorded.IsTestBuild
        && !string.Equals(recorded.Label, current, StringComparison.Ordinal)
            ? Texts.Text("VersionNoteFeederTestBuild")
            : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "check versions: {Id} could not be resolved ({Reason}); left out")]
    private static partial void LogUnresolved(ILogger logger, string id, string? reason);
}

/// <summary>The component files a record lists that are gone from the folder or changed since, each looked at as "verify" does.</summary>
internal static partial class FolderLines
{
    private const int NamedFiles = 3;

    /// <summary>
    /// The lines for <paramref name="record"/>'s folder, gone and then changed: only the component files it wrote are looked
    /// at, not config files nor the game's own files moved aside or backed up; none, logged, when the folder cannot be read.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<IReadOnlyList<FolderLine>> OfAsync(RecordedInstall recorded, InstallRecord record, string gameFolder, ILogger logger, CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Path, VerifiedFile File)> states;
        try
        {
            states = await StatesAsync(recorded, record, gameFolder, cancellationToken);
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                LogFolderUnreadable(logger, unreadable.Message);
            }

            return [];
        }

        return [.. new[] { VerifiedFile.Missing, VerifiedFile.Changed }.Select(change => LineOf(states, change)).OfType<FolderLine>()];
    }

    // What is at each component file's path; the game's own files moved aside are not looked at.
    private static async Task<IReadOnlyList<(string Path, VerifiedFile File)>> StatesAsync(RecordedInstall recorded, InstallRecord record, string gameFolder, CancellationToken cancellationToken)
    {
        OwnedFiles owned = new(recorded);
        List<(string Path, VerifiedFile File)> states = [];
        foreach ((RecordEntry entry, string full) in InstallVerification.Inside(record, gameFolder))
        {
            if (entry is { Class: EntryClass.Component, State: not EntryState.MovedAside })
            {
                states.Add((entry.Path, await InstallVerification.FileStateAsync(entry, full, owned, cancellationToken)));
            }
        }

        return states;
    }

    private static FolderLine? LineOf(IReadOnlyList<(string Path, VerifiedFile File)> states, VerifiedFile change)
    {
        string[] paths = [.. states.Where(state => state.File == change).Select(state => state.Path)];
        return paths.Length == 0 ? null : new(change, paths.Length, [.. paths.Take(NamedFiles)]);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "check versions: a folder's files could not be read ({Reason}); no files line")]
    private static partial void LogFolderUnreadable(ILogger logger, string reason);
}
