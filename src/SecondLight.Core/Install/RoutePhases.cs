using SecondLight.Core.Components;
using SecondLight.Core.Executables;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>Phase 1's check, and what it read; nothing read when a file it must read could not be.</summary>
/// <param name="Check">The blockers and warnings, with the plan resolved when its record and paths allowed.</param>
/// <param name="Read">The folder and the executable as read; null when a file could not be.</param>
internal sealed record SurveyedCheck(InstallCheck Check, FolderRead? Read);

/// <summary>The folder and the executable as phase 1 read them, which the phases after it go on from.</summary>
/// <param name="Recorded">The folder's record, read once for the survey and phase 1; null when there is none.</param>
/// <param name="Survey">The folder as surveyed.</param>
/// <param name="Agility">The executable's Agility SDK request this Windows cannot meet; null when it can, or makes none.</param>
internal sealed record FolderRead(RecordedInstall? Recorded, FolderSurvey Survey, AgilityUnmet? Agility)
{
    /// <summary>The record of <paramref name="request"/>'s install folder, read once, the survey over it, and the executable's Agility SDK request.</summary>
    /// <exception cref="IOException">A file the survey or the Agility read must read could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A file the survey or the Agility read must read could not be opened.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<FolderRead> ReadAsync(InstallRecords records, RouteInstallRequest request, string systemFolder, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await records.FindAsync(request.InstallFolder, cancellationToken);
        FolderSurvey survey = await FolderSurvey.ReadAsync(request.Survey(recorded, systemFolder), cancellationToken);
        return new(recorded, survey, await Executable.CheckAgilityAsync(request.Executable, systemFolder, cancellationToken));
    }

    /// <summary>
    /// The plan of <paramref name="request"/> over this folder placing the preview's files, a pattern's listed from a download
    /// <paramref name="cache"/> keeps.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<InstallPlan> PreviewPlanAsync(RouteInstallRequest request, DownloadCache cache, CancellationToken cancellationToken) =>
        await PatternExpansion.ExpandAsync(RoutePlans.For(request.Plan(), Survey, PreviewFiles.Instance), new KeptPackages(cache, PatternComponents.KeptDownloads), cancellationToken);

    /// <summary>What the checks read for <paramref name="plan"/> over this folder.</summary>
    public RefusalRequest Refusal(RouteInstallRequest request, InstallPlan plan) => request.Refusal(plan, Survey, Agility);
}

/// <summary>What the gather fetched, and the plan over it with its patterns expanded: what the check after the gather and the transaction take.</summary>
/// <param name="Files">The gathered files.</param>
/// <param name="Plan">The route's plan placing them.</param>
internal sealed record GatheredPlan(GatheredFiles Files, InstallPlan Plan)
{
    /// <summary>Gathers what <paramref name="request"/>'s route installs through <paramref name="gather"/>, then its plan over the gathered files and <paramref name="read"/>'s folder, patterns expanded.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<GatheredPlan> GatherAsync(PlanGather gather, RouteInstallRequest request, FolderRead read, IProgress<DownloadProgress>? downloads, CancellationToken cancellationToken)
    {
        GatheredFiles gathered = await gather.GatherAsync(request.Gather(), downloads, cancellationToken);
        return new(gathered, await PatternExpansion.ExpandAsync(RoutePlans.For(request.Plan(), read.Survey, gathered), gathered, cancellationToken));
    }

    /// <summary>Whether <paramref name="failure"/> is how the gather, or the plan over what it fetched, stops short of an install: a source's failure, or a disk failure.</summary>
    public static bool Stopped(Exception failure) =>
        ComponentFailures.IsSourceFailure(failure) || failure is IOException or UnauthorizedAccessException;
}

/// <summary>
/// The phases of an install in their order (install.md, "Order of an install"), the one place it is written: the record and the
/// survey with phase 1, the gather and the plan over its files, the check after it, the transaction. Each phase decides what it
/// decides; this only composes them, each over the request's own form for it.
/// </summary>
/// <param name="records">Reads the folder's record: once for the survey and phase 1, again for the check after the gather.</param>
/// <param name="refusals">Phase 1, and the check after the gather.</param>
/// <param name="transaction">Phase 3 on.</param>
/// <param name="gather">Phase 2.</param>
/// <param name="cache">The download cache, whose kept downloads the preview lists a pattern's files from.</param>
/// <param name="systemFolder">Windows' <c>System32</c> folder.</param>
internal sealed class RoutePhases(InstallRecords records, InstallRefusals refusals, InstallTransaction transaction, PlanGather gather, DownloadCache cache, string systemFolder)
{
    /// <summary>Phase 1 of the install as it would run now, and its preview.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<RoutePreview> PreviewAsync(RouteInstallRequest request, CancellationToken cancellationToken)
    {
        InstallCheck check = (await CheckAsync(request, cancellationToken)).Check;
        return new(check, InstallPreview.Of(check));
    }

    /// <summary>Phase 1, the gather, the plan over its files, the check after it, then the transaction; each only when the one before says yes.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public async Task<RouteInstallOutcome> InstallAsync(RouteInstallRequest request, IProgress<DownloadProgress>? downloads, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        SurveyedCheck first = await CheckAsync(request, cancellationToken);
        if (first is not { Check.CanInstall: true, Read: { } read })
        {
            return new RouteRefused(first.Check, AfterGather: false);
        }

        GatheredPlan gathered;
        try
        {
            gathered = await GatherAsync(request, read, downloads, cancellationToken);
        }
        catch (Exception failure) when (GatheredPlan.Stopped(failure))
        {
            return new RouteGatherFailed(failure);
        }

        return await AfterGatherAsync(request, read, gathered, progress, cancellationToken);
    }

    /// <summary>
    /// The record, the survey and the executable's Agility SDK request, then phase 1 over the plan of the folder as surveyed,
    /// placing the preview's files with a pattern's listed from a download the cache keeps. A game the library found unsupported is
    /// refused with its verdict, with nothing read; a folder or an executable that cannot be read leaves phase 1 the folder's own
    /// refusals and that failure to judge.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<SurveyedCheck> CheckAsync(RouteInstallRequest request, CancellationToken cancellationToken)
    {
        if (RouteRefusals.UnsupportedGame(request.Game) is { } refused)
        {
            return new(refused, null);
        }

        FolderRead read;
        try
        {
            read = await FolderRead.ReadAsync(records, request, systemFolder, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(refusals.Unreadable(request.Game, request.GameFolder, request.InstallFolder, e), null);
        }

        InstallPlan plan = await read.PreviewPlanAsync(request, cache, cancellationToken);
        return new(await refusals.CheckAsync(read.Refusal(request, plan), read.Recorded, cancellationToken), read);
    }

    /// <summary>Gathers what the route installs, then its plan over the gathered files, patterns expanded.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GatheredPlan> GatherAsync(RouteInstallRequest request, FolderRead read, IProgress<DownloadProgress>? downloads, CancellationToken cancellationToken) =>
        GatheredPlan.GatherAsync(gather, request, read, downloads, cancellationToken);

    // The check after the gather over gathered's plan and the record read again after the downloads (minutes of them may have
    // changed it), then, when it says yes, the transaction over that record, applying the plan as the check made it concrete.
    private async Task<RouteInstallOutcome> AfterGatherAsync(RouteInstallRequest request, FolderRead read, GatheredPlan gathered, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        RefusalRequest refusal = read.Refusal(request, gathered.Plan);
        RecordedInstall? recorded = await records.FindAsync(refusal.InstallFolder, cancellationToken);
        InstallCheck check = await refusals.CheckGatheredAsync(refusal, recorded, gathered.Files, cancellationToken);
        return check.CanInstall ? await RunAsync(gathered.Plan, recorded, check, progress, cancellationToken) : new RouteRefused(check, AfterGather: true);
    }

    // The transaction over recorded, applying the plan as check made it concrete.
    private async Task<RouteInstallOutcome> RunAsync(InstallPlan plan, RecordedInstall? recorded, InstallCheck check, IProgress<InstallProgress>? progress, CancellationToken cancellationToken) =>
        new RouteTransactionRan(await transaction.RunAsync(plan, recorded, check.Resolved, progress, cancellationToken));
}
