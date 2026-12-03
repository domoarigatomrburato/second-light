using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>
/// The process-wide pieces both engine factories build over (<see cref="InstallEngines"/>, <see cref="DlssEngines"/>): the
/// process's seams, the records, the sources, and what the transaction runs on over one set of shared places (the registry and
/// the layer folder) for the checks, the transaction and the taking back alike.
/// </summary>
internal sealed class JobPieces : IDisposable
{
    /// <param name="host">The process's seams.</param>
    /// <param name="net">The network's limits.</param>
    public JobPieces(ServiceHost host, NetOptions net)
    {
        Host = host;
        Records = new(host.Loggers.CreateLogger<InstallRecords>(), host.Time);
        Sources = new(host, net);
        Parts = TransactionParts.Real(Records, host.GameStates, host.Space, host.Processes, host.Time, host.Loggers.CreateLogger<InstallTransaction>()) with
        {
            Shared = new(host.User, host.Machine, SharedPlaces.LayerFolderOf(host.Folders)),
        };
    }

    /// <summary>The process's seams.</summary>
    public ServiceHost Host { get; }

    /// <summary>Reads and saves the folders' records.</summary>
    public InstallRecords Records { get; }

    /// <summary>The network client and the download cache.</summary>
    public JobSources Sources { get; }

    /// <summary>What the transaction runs on, logging as the transaction.</summary>
    public TransactionParts Parts { get; }

    /// <summary>What the transaction runs on, logging as <typeparamref name="T"/>.</summary>
    public TransactionParts PartsFor<T>() => Parts with { Logger = Host.Loggers.CreateLogger<T>() };

    /// <summary>The install's checks against the machine, over the same shared places.</summary>
    public InstallRefusals Refusals() =>
        new(Host.Access, Host.Processes, Host.Space, Host.Loggers.CreateLogger<InstallRefusals>()) { Shared = Parts.Shared };

    /// <summary>A logger named for <typeparamref name="T"/>.</summary>
    public ILogger Logger<T>() => Host.Loggers.CreateLogger<T>();

    public void Dispose() => Sources.Dispose();
}
