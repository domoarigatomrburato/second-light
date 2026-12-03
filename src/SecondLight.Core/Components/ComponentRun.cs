using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Net;

namespace SecondLight.Core.Components;

/// <summary>
/// One job's view of where components come from (an install, an uninstall, "update all", an
/// autopilot pass): every source built fresh, so the run owns every memory of this area (the
/// mirror catalog, NVIDIA's runtime list, each component's latest tag, release list and release
/// page). Two installs in one job share one answer; the next job asks again. The API cache on disk
/// belongs to the <see cref="NetClient"/> and is shared across runs.
/// </summary>
public sealed class ComponentRun
{
    /// <summary>Builds a run from the process-wide pieces; every shared resolution runs under <paramref name="cancellationToken"/>, the job's.</summary>
    public ComponentRun(NetClient client, DownloadCache cache, TimeProvider time, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loggers);
        Releases = new(client, time, loggers.CreateLogger<GitHubReleases>(), cancellationToken);
        Nvidia = new(Releases, loggers.CreateLogger<NvidiaRuntimes>(), cancellationToken);
        Mirror = new(Releases, Nvidia, loggers.CreateLogger<MirrorCatalog>(), cancellationToken);
        Sources = new(Releases, client, time, loggers.CreateLogger<ComponentSources>(), cancellationToken);
        ReShade = new(client, cache, loggers.CreateLogger<ReShadeSource>(), cancellationToken);
        Feeder = new(Releases, loggers.CreateLogger<FeederSource>(), cancellationToken);
        OptiScaler = new(Releases, cache, loggers.CreateLogger<OptiScalerSource>(), cancellationToken);
    }

    /// <summary>GitHub's releases, each list read once per run.</summary>
    public GitHubReleases Releases { get; }

    public NvidiaRuntimes Nvidia { get; }

    /// <summary>The mirror's builds by family, NVIDIA's in front.</summary>
    public MirrorCatalog Mirror { get; }

    /// <summary>The components resolved by their catalog rule.</summary>
    public ComponentSources Sources { get; }

    public ReShadeSource ReShade { get; }

    public FeederSource Feeder { get; }

    public OptiScalerSource OptiScaler { get; }
}
