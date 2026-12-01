using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Platform;
using SecondLight.Core.State;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// An install of a route as one call, and its preview (install.md, "Order of an install"), over the job's sources: the public
/// face of <see cref="RoutePhases"/>, which puts the phases in order. Built per job.
/// </summary>
public sealed class RouteInstaller
{
    private readonly RoutePhases _phases;

    /// <param name="records">Reads and saves the folder's record.</param>
    /// <param name="store">The per-game state: the failure note.</param>
    /// <param name="access">Answers whether the folder can be written.</param>
    /// <param name="processes">The running programs: the install is refused while the game runs.</param>
    /// <param name="space">The drives' free space.</param>
    /// <param name="time">The clock of the note and of the retries.</param>
    /// <param name="loggers">Where each phase logs.</param>
    /// <param name="run">The job's view of the sources.</param>
    /// <param name="files">Fetches the components into the download cache, checked.</param>
    /// <param name="cache">The download cache, whose kept downloads the preview lists a pattern's files from.</param>
    /// <param name="systemFolder">Windows' <c>System32</c> folder, whose <c>d3dcompiler_47.dll</c> the game's is compared with.</param>
    /// <remarks>No registry or layer folder is wired yet (M7 does), so a plan with layer or preference steps is refused.</remarks>
    public RouteInstaller(
        InstallRecords records,
        GameStateStore store,
        IFolderAccess access,
        IProcesses processes,
        IFreeSpace space,
        TimeProvider time,
        ILoggerFactory loggers,
        ComponentRun run,
        ComponentFiles files,
        DownloadCache cache,
        string systemFolder)
    {
        ArgumentNullException.ThrowIfNull(loggers);
        _phases = new(
            records,
            new InstallRefusals(access, processes, space, loggers.CreateLogger<InstallRefusals>()),
            new InstallTransaction(records, store, space, processes, time, loggers.CreateLogger<InstallTransaction>()),
            new PlanGather(run, files, loggers.CreateLogger<PlanGather>()),
            cache,
            systemFolder);
    }

    /// <summary>The install over phases built by the caller: the tests' crash, full-drive and lock points and shared places among them.</summary>
    internal RouteInstaller(RoutePhases phases) => _phases = phases;

    /// <summary>
    /// "What will happen?": phase 1 over the plan of the folder as it is now, its files known by name and a pattern's files
    /// listed from a download the cache keeps. Makes no request and writes nothing.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task<RoutePreview> PreviewAsync(RouteInstallRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _phases.PreviewAsync(request, cancellationToken);
    }

    /// <summary>
    /// Installs: phase 1, the gather, the plan again over the gathered files and its patterns expanded, the check after the
    /// gather, then the transaction; each only when the one before says yes. Nothing is downloaded before phase 1 passes,
    /// and nothing written into the game folder before the check after the gather passes.
    /// </summary>
    /// <param name="request">What is installed, and where.</param>
    /// <param name="downloads">Where the gather reports its downloads.</param>
    /// <param name="progress">Where the transaction reports its steps.</param>
    /// <param name="cancellationToken">Stops the install: before the transaction, as it is; during it, rolled back.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled; during the transaction, after its rollback.</exception>
    public Task<RouteInstallOutcome> InstallAsync(RouteInstallRequest request, IProgress<DownloadProgress>? downloads, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _phases.InstallAsync(request, downloads, progress, cancellationToken);
    }
}
