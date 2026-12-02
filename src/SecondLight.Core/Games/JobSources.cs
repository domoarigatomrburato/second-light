using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>Where a job's components come from: the process's network client and download cache, and each job's run over them.</summary>
internal sealed class JobSources : IDisposable
{
    private const string CacheFolder = "cache";

    private readonly ServiceHost _host;
    private readonly NetClient _client;

    /// <param name="host">The process's seams.</param>
    /// <param name="net">The network's limits.</param>
    public JobSources(ServiceHost host, NetOptions net)
    {
        _host = host;
        string cacheRoot = Path.Join(host.DataFolder, CacheFolder);
        _client = new(host.Http, net, host.Time, cacheRoot, host.Loggers.CreateLogger<NetClient>());
        Cache = new(_client, cacheRoot, host.Signatures, host.Time, host.Loggers.CreateLogger<DownloadCache>());
    }

    /// <summary>The download cache, below the tool's data folder.</summary>
    public DownloadCache Cache { get; }

    /// <summary>The gather of a new run under <paramref name="cancellationToken"/>, the job's.</summary>
    public PlanGather Gather(CancellationToken cancellationToken) =>
        new(Run(cancellationToken), new ComponentFiles(Cache), _host.Loggers.CreateLogger<PlanGather>());

    /// <summary>"Check versions" over the games of <paramref name="games"/> that have facts, their records read through <paramref name="records"/>, in a new run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<IReadOnlyList<GameVersions>> CheckVersionsAsync(IInstallRecords records, IReadOnlyList<GameView> games, CancellationToken cancellationToken) =>
        new VersionCheck(records, Run(cancellationToken), _host.Loggers.CreateLogger<VersionCheck>())
            .CheckAsync([.. games.Where(game => game.Facts is not null).Select(game => new VersionCheckRequest(game.InstallFolder, game.Facts!))], cancellationToken);

    public void Dispose() => _client.Dispose();

    // One job's view of the sources, under its token.
    private ComponentRun Run(CancellationToken cancellationToken) => new(_client, Cache, _host.Time, _host.Loggers, cancellationToken);
}
