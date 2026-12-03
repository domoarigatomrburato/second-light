using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;

namespace SecondLight.Core.Games;

/// <summary>
/// Builds the DLSS jobs' engines, each ready, over the install's sources, records, state and shared places and the person's
/// settings: NVIDIA's newest, the update, restore original, update all's choice and its pass. Each job logs as itself.
/// </summary>
/// <param name="host">The process's seams.</param>
/// <param name="sources">The network client and the download cache.</param>
/// <param name="parts">What install's transaction and taking back run on, with the shared places.</param>
/// <param name="refusals">Builds install's checks against the machine, over the same shared places.</param>
internal sealed class DlssEngines(ServiceHost host, JobSources sources, TransactionParts parts, Func<InstallRefusals> refusals)
{
    /// <summary>NVIDIA's newest runtimes, in a new run under the job's token.</summary>
    public NvidiaStamps Newest(CancellationToken cancellationToken) => sources.Stamps(sources.Run(cancellationToken), cancellationToken);

    /// <summary>The DLSS update, in a new run of NVIDIA's stamps and list under the job's token: one game's, or update all's pass.</summary>
    public DlssUpdate Update(CancellationToken cancellationToken)
    {
        ComponentRun run = sources.Run(cancellationToken);
        return new(Parts<DlssUpdate>(JobWording.Update), sources.Stamps(run, cancellationToken), run.Nvidia, sources.Files());
    }

    /// <summary>Restore original.</summary>
    public DlssRestore Restore() => new(Parts<DlssRestore>(JobWording.Restore));

    /// <summary>Which games update all takes.</summary>
    public UpdateAllChoice Choice() => new(Parts<UpdateAllChoice>(JobWording.Update));

    /// <summary>Update all in one run of NVIDIA's stamps and list under the job's token, each game's turn under the job lock <paramref name="runs"/> take.</summary>
    public DlssUpdateAll UpdateAll(LockedRuns runs, CancellationToken cancellationToken) =>
        new(Choice(), (game, token) => runs.TakeAsync(GameService.Jobs.DlssUpdateAll, game, token), Update(cancellationToken), host.Space, host.Loggers.CreateLogger<DlssUpdateAll>());

    // The DLSS job's pieces, in its words, logging as TJob.
    private DlssJobParts Parts<TJob>(JobWording words) =>
        new(parts with { Logger = host.Loggers.CreateLogger<TJob>() }, refusals(), host.ToolVersion, host.Settings, words);
}
