using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What a gather fetches for: the route, the game and the card, the settings, and the person's override.</summary>
/// <param name="Route">The chosen route.</param>
/// <param name="Facts">The game and the card.</param>
/// <param name="Read">The person's settings as the route reads them (<see cref="ShownSettings.Reset"/>).</param>
/// <param name="Components">The components the route installs, in catalog order (<see cref="RouteComponents.Of"/>).</param>
internal sealed record GatherRequest(RouteId Route, RouteFacts Facts, RouteSettings Read, IReadOnlyList<string> Components)
{
    /// <summary>
    /// What installing <paramref name="record"/> again would gather for, on the game as <paramref name="facts"/> read it today: its
    /// route, and its choices as the route reads them now.
    /// </summary>
    public static GatherRequest Again(InstallRecord record, RouteFacts facts)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record.Route, facts, ShownSettings.Reset(record.Route, facts, record.Choices), RouteComponents.For(record.Route, facts, record.Choices));
    }

    /// <summary>"Install anyway": an <c>nvngx_dlssnr.dll</c> build that does not match the card is placed (a one-off).</summary>
    public bool PlaceMismatch { get; init; }

    /// <summary>The tool's own copy of the person's frame generation files (<c>own-fg</c> in its data folder), as phase 1 was given it; null when it has none.</summary>
    public string? OwnFrameGenerationStore { get; init; }
}

/// <summary>
/// Phase 2 of an install (install.md, "Order of an install"): every component the route installs resolved, downloaded,
/// verified and unpacked into the download cache, and nothing else written; each placed file's facts taken once. The
/// person's choices pick the builds; a ray-reconstruction runtime that cannot be fetched is a skipped line, not a failure.
/// </summary>
/// <param name="run">The job's view of the sources.</param>
/// <param name="files">Fetches a resolved component or a build into the cache, checked.</param>
/// <param name="logger">Where a runtime source that failed before the next one served is logged.</param>
internal sealed class PlanGather(ComponentRun run, ComponentFiles files, ILogger logger)
{
    /// <summary>The label recorded for the person's own <c>renodx-dlss5</c> add-on.</summary>
    internal const string OwnFileLabel = "own file";

    /// <summary>Gathers what <paramref name="request"/>'s route installs.</summary>
    /// <exception cref="ComponentException">A component could not be resolved, its release changed shape, no build fits, or a pin is missing.</exception>
    /// <exception cref="NetException">A download failed or was refused.</exception>
    /// <exception cref="Archives.ArchiveException">An archive was refused.</exception>
    /// <exception cref="Components.GitHub.ReleaseDataException">A source answered with something that is not release data.</exception>
    /// <exception cref="IOException">The download cache could not be written, its drive full among the causes.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GatheredFiles> GatherAsync(GatherRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return EachAsync(request, new(files, new GatheredFiles(), progress, cancellationToken), cancellationToken);
    }

    // Each id in the route's order, resolved then fetched, so a required file that fails stops the gather before the later
    // ones are resolved.
    private async Task<GatheredFiles> EachAsync(GatherRequest request, BuildFetch fetch, CancellationToken cancellationToken)
    {
        ComponentResolution resolution = new(new SourceAnswers(run, cancellationToken), request);
        var gathers = ComponentGathers.Of(run, fetch, request, resolution.Read, logger, cancellationToken);
        foreach (string id in request.Components)
        {
            ResolvedComponent resolved = await resolution.ResolveAsync(id);
            await resolved.GatherAsync(gathers);
        }

        return fetch.Gathered;
    }
}
