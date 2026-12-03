using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;

namespace SecondLight.Core.Games;

/// <summary>Where a job's components come from: the process's network client and download cache, and each job's run over them.</summary>
internal sealed class JobSources : IDisposable
{
    private const string CacheFolder = "cache";

    // The stamps of NVIDIA's runtimes, kept by tag beside the downloads they were read from.
    private const string StampsName = "nvidia-runtime-stamps.json";

    private readonly ServiceHost _host;
    private readonly NetClient _client;
    private readonly string _stampsFile;

    /// <param name="host">The process's seams.</param>
    /// <param name="net">The network's limits.</param>
    public JobSources(ServiceHost host, NetOptions net)
    {
        _host = host;
        string cacheRoot = Path.Join(host.DataFolder, CacheFolder);
        _client = new(host.Http, net, host.Time, cacheRoot, host.Loggers.CreateLogger<NetClient>());
        _stampsFile = Path.Join(cacheRoot, StampsName);
        Cache = new(_client, cacheRoot, host.Signatures, host.Time, host.Loggers.CreateLogger<DownloadCache>());
    }

    /// <summary>The download cache, below the tool's data folder.</summary>
    public DownloadCache Cache { get; }

    /// <summary>The gather of a new run under <paramref name="cancellationToken"/>, the job's.</summary>
    public PlanGather Gather(CancellationToken cancellationToken) =>
        new(Run(cancellationToken), Files(), _host.Loggers.CreateLogger<PlanGather>());

    /// <summary>NVIDIA's newest runtimes' stamps over <paramref name="run"/>'s list, kept in the download cache's folder.</summary>
    public NvidiaStamps Stamps(ComponentRun run, CancellationToken cancellationToken) =>
        new(run.Nvidia, Files(), _stampsFile, _host.Time, _host.Loggers.CreateLogger<NvidiaStamps>(), cancellationToken);

    /// <summary>Fetches a build into the download cache, checked.</summary>
    public ComponentFiles Files() => new(Cache);

    /// <summary>One job's view of the sources, under its token.</summary>
    public ComponentRun Run(CancellationToken cancellationToken) => new(_client, Cache, _host.Time, _host.Loggers, cancellationToken);

    public void Dispose() => _client.Dispose();
}
