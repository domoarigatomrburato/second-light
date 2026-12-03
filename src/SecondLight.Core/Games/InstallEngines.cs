using Microsoft.Extensions.Logging;
using SecondLight.Core.Install;
using SecondLight.Core.Net;
using SecondLight.Core.Records;

namespace SecondLight.Core.Games;

/// <summary>
/// Builds the engines a job runs, each ready, over the process-wide pieces (handoff, "For M7"): the sources, the records, the
/// per-game state and one set of shared places (the registry and the layer folder) for the checks, the transaction and the
/// taking back alike. Each engine logs as itself; the DLSS jobs' engines are built apart (<see cref="DlssEngines"/>).
/// </summary>
internal sealed class InstallEngines : IDisposable
{
    private readonly ServiceHost _host;
    private readonly JobSources _sources;
    private readonly TransactionParts _parts;

    /// <param name="host">The process's seams.</param>
    /// <param name="net">The network's limits.</param>
    public InstallEngines(ServiceHost host, NetOptions net)
    {
        _host = host;
        Records = new(host.Loggers.CreateLogger<InstallRecords>(), host.Time);
        _sources = new(host, net);
        _parts = Parts(host, Records);
        Dlss = new(host, _sources, _parts, Refusals);
    }

    /// <summary>Reads and saves the folders' records.</summary>
    public InstallRecords Records { get; }

    /// <summary>The DLSS jobs' engines, over the same sources, records, state and shared places.</summary>
    public DlssEngines Dlss { get; }

    /// <summary>The route install and its preview, under the job's token.</summary>
    public GameInstaller Installer(CancellationToken cancellationToken) =>
        new(_host, Records, new RouteInstaller(new RoutePhases(Records, Refusals(), Transaction(), _sources.Gather(cancellationToken), _sources.Cache, _host.SystemFolder)));

    /// <summary>The uninstall, each line of a removal said to <paramref name="lines"/>.</summary>
    public GameUninstall Uninstall(IProgress<string>? lines) =>
        new(new LayerTakeBack(_parts with { Logger = _host.Loggers.CreateLogger<LayerTakeBack>() }) { Lines = lines }, Records, _host.ToolVersion);

    /// <summary>The transaction: the recovery of one an earlier run left open, and the layer files' clean-up.</summary>
    public InstallTransaction Transaction() => new(_parts);

    /// <summary>"Check versions", in a new run under the job's token.</summary>
    public VersionCheck VersionCheck(CancellationToken cancellationToken) =>
        new(Records, _sources.Run(cancellationToken), _host.Loggers.CreateLogger<VersionCheck>());

    public void Dispose() => _sources.Dispose();

    // What the transaction, the taking back and the DLSS jobs run on, over the one set of shared places.
    private static TransactionParts Parts(ServiceHost host, InstallRecords records) =>
        TransactionParts.Real(records, host.GameStates, host.Space, host.Processes, host.Time, host.Loggers.CreateLogger<InstallTransaction>()) with
        {
            Shared = new(host.User, host.Machine, SharedPlaces.LayerFolderOf(host.Folders)),
        };

    // The install's checks against the machine, over the same shared places.
    private InstallRefusals Refusals() =>
        new(_host.Access, _host.Processes, _host.Space, _host.Loggers.CreateLogger<InstallRefusals>()) { Shared = _parts.Shared };
}
