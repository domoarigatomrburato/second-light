using Microsoft.Extensions.Logging;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// Phase 1 of an install (install.md, "Order of an install"): every check that can say no, read-only, all of
/// them reported rather than the first, with the warnings. Writes nothing, starts nothing, requests nothing:
/// the folder's access and the running processes are asked, never probed.
/// </summary>
/// <param name="access">Answers whether the folder can be written.</param>
/// <param name="processes">Lists the running processes.</param>
/// <param name="space">Answers the drive's free space.</param>
/// <param name="logger">Where record entries leading outside the game folder are logged.</param>
internal sealed class InstallRefusals(IFolderAccess access, IProcesses processes, IFreeSpace space, ILogger logger)
{
    /// <summary>The registry and the layer folder a plan's layer and graphics preference steps are resolved against, as the transaction's.</summary>
    internal SharedPlaces? Shared { get; init; }

    /// <summary>
    /// Every blocker of <paramref name="request"/> and its warnings, over the folder's record as <paramref name="recorded"/> (the
    /// one the survey read), with the plan made concrete when its record and paths allow.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<InstallCheck> CheckAsync(RefusalRequest request, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        InstallRefused? planRefusal = InstallChecks.Logged(InstallChecks.RefusalOf(request.Plan, recorded, Shared), request.Plan, recorded, logger);
        InstallPaths paths = new(request.Plan.GameFolder);
        var prior = PriorInstall.Of(planRefusal is null ? recorded : null, paths, logger);
        Task<IReadOnlyList<string>> warnings = InstallWarnings.ForAsync(request, prior, cancellationToken);
        List<InstallBlocker> blockers = await RouteBlockersAsync(request, prior, cancellationToken);
        ResolvedInstall? resolved = await FolderAndPlanAsync(blockers, Planned(request, prior, planRefusal), "RefusalGameRunning", cancellationToken);
        return new(blockers, [.. Unfinished(recorded), .. await warnings]) { Resolved = resolved };
    }

    /// <summary>
    /// The checks every plan meets whatever its route, each blocker added to <paramref name="blockers"/>: the folder missing or
    /// not writable, a program from it running (in <paramref name="runningTextId"/>'s words), the plan's refusal by the record;
    /// then the plan made concrete and what it meets: a file it must read and cannot, files held, too little room.
    /// </summary>
    /// <returns>The plan made concrete; null when the record refused it or a file could not be read.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal async Task<ResolvedInstall?> FolderAndPlanAsync(List<InstallBlocker> blockers, PlanChecked planned, string runningTextId, CancellationToken cancellationToken)
    {
        blockers.AddRange(FolderBlockers(planned.Game, planned.GameFolder, planned.InstallFolder, runningTextId));
        if (planned.Refusal is { } refused)
        {
            blockers.Add(new(refused.ByRecord ? BlockerKind.Record : BlockerKind.Plan, refused.Text));
            return null;
        }

        return await ResolvedAsync(planned.Plan, new(planned.Plan.GameFolder), planned.Prior, blockers, cancellationToken);
    }

    // The game, the route, the settings and the card.
    private static async Task<List<InstallBlocker>> RouteBlockersAsync(RefusalRequest request, PriorInstall prior, CancellationToken cancellationToken) =>
        [.. await RouteRefusals.CheckAsync(request, prior, cancellationToken)];

    private static PlanChecked Planned(RefusalRequest request, PriorInstall prior, InstallRefused? planRefusal) =>
        new(request.Game, request.GameFolder, request.InstallFolder, request.Plan, prior, planRefusal);

    // An open record: the transaction recovers it before this install, which the preview does not simulate.
    private static IEnumerable<string> Unfinished(RecordedInstall? recorded) => recorded?.State switch
    {
        InstallState.Installing => [Texts.Text("WarningUnfinishedInstall")],
        InstallState.Removing => [Texts.Text("WarningUnfinishedRemoval")],
        _ => [],
    };

    /// <summary>
    /// Phase 1 when the folder or the executable could not be read (<paramref name="failure"/>): the folder's own refusals
    /// (missing, denied, the game running) when it has any, since the failure is theirs or the install stops anyway; else the
    /// failure, as a file the install must read first and cannot.
    /// </summary>
    public InstallCheck Unreadable(GameEntry game, string gameFolder, string installFolder, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        List<InstallBlocker> blockers = [.. FolderBlockers(game, gameFolder, installFolder)];
        return new(blockers is [] ? [FolderRefusals.Unreadable(failure)] : blockers, []);
    }

    /// <summary>
    /// Why the install cannot go ahead while the game runs; null when nothing from its folders runs. Part of
    /// <see cref="CheckAsync"/>, and asked again just before the transaction, since gathering can take minutes.
    /// </summary>
    public InstallBlocker? GameRunning(string gameFolder, string installFolder, string textId = "RefusalGameRunning") =>
        FolderRefusals.GameRunning(processes, gameFolder, installFolder, textId);

    /// <summary>Why <paramref name="installFolder"/> cannot be written: missing, or not writable, worded for a store folder; null when it can.</summary>
    internal InstallBlocker? Access(GameEntry game, string installFolder) => FolderRefusals.Access(access, game, installFolder);

    // The folder missing or not writable, then a program from it running, in runningTextId's words.
    private IEnumerable<InstallBlocker> FolderBlockers(GameEntry game, string gameFolder, string installFolder, string runningTextId = "RefusalGameRunning") =>
        new[] { Access(game, installFolder), GameRunning(gameFolder, installFolder, runningTextId) }.OfType<InstallBlocker>();

    // The plan made concrete, and what it meets: a file it must read and cannot, files held, too little room. An
    // unwritable folder answers every lock check as held, so its own refusal says it, once.
    private async Task<ResolvedInstall?> ResolvedAsync(InstallPlan plan, InstallPaths paths, PriorInstall prior, List<InstallBlocker> blockers, CancellationToken cancellationToken)
    {
        bool writable = !blockers.Exists(blocker => blocker.Kind is BlockerKind.FolderDenied or BlockerKind.StoreFolder or BlockerKind.FolderMissing);
        ResolvedInstall resolved;
        try
        {
            resolved = await new InstallResolver(logger) { Shared = Shared }.ResolveAsync(plan, paths, prior, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            blockers.AddIfAny(writable ? FolderRefusals.Unreadable(e) : null);
            return null;
        }

        if (writable)
        {
            blockers.AddRange(FolderRefusals.Locked(resolved));
            blockers.AddRange(FolderRefusals.FreeSpace(space, resolved));
        }

        return resolved;
    }
}

/// <summary>Adding a blocker when there is one.</summary>
internal static class BlockerLists
{
    public static void AddIfAny(this List<InstallBlocker> blockers, InstallBlocker? blocker)
    {
        if (blocker is not null)
        {
            blockers.Add(blocker);
        }
    }
}

/// <summary>A plan the route-independent checks meet: the game and its folders, the plan, the previous install, and the record's refusal of the plan.</summary>
internal sealed record PlanChecked(GameEntry Game, string GameFolder, string InstallFolder, InstallPlan Plan, PriorInstall Prior, InstallRefused? Refusal);

/// <summary>
/// The check after the gather, beside phase 1 at the same seam; <see cref="RouteInstaller"/> puts it in its place among the
/// phases.
/// </summary>
internal static class GatheredCheck
{
    /// <summary>
    /// The check after the gather and before phase 3 (install.md, "Order of an install"): <see cref="InstallRefusals.CheckAsync"/> again over
    /// <paramref name="request"/>'s plan as gathered and expanded (<see cref="Plans.PatternExpansion"/>), with the record read again
    /// after the downloads (<paramref name="recorded"/>), so the free space is weighed over the real files and the record, the
    /// game's running and the locks are asked again after minutes of downloads, and the
    /// refusals that need the gathered versions (<see cref="GatheredRefusals.For"/>) or them with the folder as surveyed
    /// (<see cref="GatheredRefusals.OverSurvey"/>). A pattern the download did not reveal
    /// refuses the install. Writes nothing.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<InstallCheck> CheckGatheredAsync(this InstallRefusals refusals, RefusalRequest request, RecordedInstall? recorded, Plans.PlanFiles gathered, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(gathered);
        ArgumentNullException.ThrowIfNull(refusals);
        InstallCheck check = await refusals.CheckAsync(request, recorded, cancellationToken);
        return check with
        {
            Blockers =
            [
                .. check.Blockers,
                .. Unrevealed(request.Plan),
                .. GatheredRefusals.For(request, gathered),
                .. GatheredRefusals.OverSurvey(request, gathered),
            ],
        };
    }

    // A pattern left after the expansion: its package holds no file it names, a layout not taken on trust.
    private static IEnumerable<InstallBlocker> Unrevealed(InstallPlan plan) =>
        plan.Groups.SelectMany(group => group.Steps).OfType<PlacePattern>()
            .Select(pattern => new InstallBlocker(BlockerKind.Plan, Texts.Format("RefusalPatternUnrevealed", pattern.Path, pattern.Component)));

}
