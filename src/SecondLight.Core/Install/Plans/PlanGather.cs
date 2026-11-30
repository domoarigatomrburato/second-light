using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What a gather fetches for: the route, the game and the card, the settings, and the person's override.</summary>
/// <param name="Route">The chosen route.</param>
/// <param name="Facts">The game and the card.</param>
/// <param name="Settings">The person's settings; only those the route shows are read.</param>
internal sealed record GatherRequest(RouteId Route, RouteFacts Facts, RouteSettings Settings)
{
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

    // The ids gathered their own way; any other the route needs is gathered as its source resolves it.
    private static readonly FrozenDictionary<string, Func<Gathers, Task>> _special = new Dictionary<string, Func<Gathers, Task>>(StringComparer.Ordinal)
    {
        [ComponentIds.ReShade] = gathers => gathers.Releases.ReShadeAsync(),
        [ComponentIds.Renodx] = async gathers => await gathers.Mirror.RenodxAsync(await gathers.Releases.FeederTagAsync()),
        [ComponentIds.RenodxSf] = gathers => gathers.Mirror.ShortFuseAsync(),
        [ComponentIds.Dlssnr] = gathers => gathers.Mirror.DlssnrAsync(),
        [ComponentIds.Dlss] = gathers => gathers.Runtimes.DlssAsync(),
        [ComponentIds.Dlssd] = gathers => gathers.Runtimes.RayReconstructionAsync(),
        [ComponentIds.Dlssg] = gathers => gathers.Runtimes.FrameGenerationAsync(),
        [ComponentIds.Feeder] = gathers => gathers.Releases.FeederAsync(),
        [ComponentIds.Lumenite] = gathers => gathers.Releases.LumeniteAsync(),
        [ComponentIds.OptiScaler] = gathers => gathers.OptiScaler.PackageAsync(),
        [ComponentIds.OwnFrameGeneration] = gathers => gathers.OptiScaler.OwnFilesAsync(),

        // RTX 40 multi-frame generation is an extra the install carries on without (routes.md, "Frame generation").
        [ComponentIds.Mfg] = gathers => gathers.Releases.OptionalAsync(ComponentIds.Mfg),
        [ComponentIds.AsiLoader] = gathers => gathers.Releases.OptionalAsync(ComponentIds.AsiLoader),

        // The Remix runtime swap replaces nothing when the mod's runtime has the pass or is ours: the check after the gather
        // refuses only a needed swap whose download failed.
        [ComponentIds.RemixRuntime] = gathers => gathers.Releases.RemixRuntimeAsync(),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gathers what <paramref name="request"/>'s route installs.</summary>
    /// <exception cref="ComponentException">A component could not be resolved, its release changed shape, no build fits, or a pin is missing.</exception>
    /// <exception cref="NetException">A download failed or was refused.</exception>
    /// <exception cref="Archives.ArchiveException">An archive was refused.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<GatheredFiles> GatherAsync(GatherRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        IReadOnlyList<string> ids = RouteComponents.For(request.Route, request.Facts, request.Settings);
        BuildFetch fetch = new(run.Mirror, files, new GatheredFiles(), progress, cancellationToken);
        return EachAsync(ids, GathersOf(request, fetch, cancellationToken), fetch.Gathered);
    }

    // Each part of the gather, over the settings as the route reads them.
    private Gathers GathersOf(GatherRequest request, BuildFetch fetch, CancellationToken cancellationToken)
    {
        RouteSettings read = ShownSettings.Reset(request.Route, request.Facts, request.Settings);
        return new(new(run, fetch, request, read, cancellationToken), new(fetch, request, read, cancellationToken), new(fetch, read, logger), new(run, fetch, request, read, cancellationToken));
    }

    // Each id in the route's order, so a required file that fails stops the gather before the later ones are fetched.
    private static async Task<GatheredFiles> EachAsync(IReadOnlyList<string> ids, Gathers gathers, GatheredFiles gathered)
    {
        foreach (string id in ids)
        {
            await (_special.TryGetValue(id, out Func<Gathers, Task>? special) ? special(gathers) : gathers.Releases.ComponentAsync(id));
        }

        return gathered;
    }

    private sealed record Gathers(ReleaseGather Releases, MirrorGather Mirror, RuntimeGather Runtimes, OptiScalerGather OptiScaler);
}
