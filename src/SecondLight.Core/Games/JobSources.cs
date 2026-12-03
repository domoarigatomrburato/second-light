using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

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

    /// <summary>"Check versions" over the games of <paramref name="games"/> that have facts, their records read through <paramref name="records"/>, in a new run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<IReadOnlyList<GameVersions>> CheckVersionsAsync(IInstallRecords records, IReadOnlyList<GameView> games, CancellationToken cancellationToken) =>
        new VersionCheck(records, Run(cancellationToken), _host.Loggers.CreateLogger<VersionCheck>())
            .CheckAsync([.. games.Where(game => game.Facts is not null).Select(game => new VersionCheckRequest(game.InstallFolder, game.Facts!))], cancellationToken);

    /// <summary>
    /// NVIDIA's newest runtimes in a new run under <paramref name="cancellationToken"/>, the job's: the stamps, kept in the download
    /// cache's folder, and the run's list whose tag they pin, which the update's files are fetched at.
    /// </summary>
    public (NvidiaStamps Stamps, NvidiaRuntimes Runtimes) Nvidia(CancellationToken cancellationToken)
    {
        ComponentRun run = Run(cancellationToken);
        return (new NvidiaStamps(run.Nvidia, Files(), _stampsFile, _host.Time, _host.Loggers.CreateLogger<NvidiaStamps>(), cancellationToken), run.Nvidia);
    }

    /// <summary>The DLSS update of one game over <paramref name="parts"/>, in a new run of NVIDIA's stamps and list under <paramref name="cancellationToken"/>.</summary>
    public (NvidiaStamps Stamps, DlssUpdate Update) DlssUpdate(DlssJobParts parts, CancellationToken cancellationToken)
    {
        (NvidiaStamps stamps, NvidiaRuntimes runtimes) = Nvidia(cancellationToken);
        return (stamps, new(parts, stamps, runtimes, Files()));
    }

    /// <summary>Fetches a build into the download cache, checked.</summary>
    public ComponentFiles Files() => new(Cache);

    public void Dispose() => _client.Dispose();

    // One job's view of the sources, under its token.
    private ComponentRun Run(CancellationToken cancellationToken) => new(_client, Cache, _host.Time, _host.Loggers, cancellationToken);
}
