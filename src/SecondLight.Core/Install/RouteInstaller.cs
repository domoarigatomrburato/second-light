using SecondLight.Core.Net;

namespace SecondLight.Core.Install;

/// <summary>
/// An install of a route as one call, and its preview (install.md, "Order of an install"), over the job's sources: the face of
/// <see cref="RoutePhases"/>, which puts the phases in order, that the games service reaches. Built per job.
/// </summary>
internal sealed class RouteInstaller
{
    private readonly RoutePhases _phases;

    /// <summary>The install over phases built by the caller: the game service's job parts, or a test's with its crash, full-drive and lock points.</summary>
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
