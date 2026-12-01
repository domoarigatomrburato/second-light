namespace SecondLight.Core.Install;

/// <summary>
/// How an install through <see cref="RouteInstaller"/> ended: which phase stopped it before anything was written, or what the
/// transaction did.
/// </summary>
public abstract record RouteInstallOutcome
{
    private protected RouteInstallOutcome()
    {
    }
}

/// <summary>
/// A check refused: phase 1, before anything was downloaded or written; or the check after the gather, with what was downloaded
/// kept in the cache and nothing written into the game folder.
/// </summary>
/// <param name="Check">The blockers and warnings found.</param>
/// <param name="AfterGather">Whether the check after the gather refused, rather than phase 1.</param>
public sealed record RouteRefused(InstallCheck Check, bool AfterGather) : RouteInstallOutcome;

/// <summary>The gather stopped (a download, a release of another shape, no usable build, a full cache drive): nothing was written into the game folder.</summary>
/// <param name="Failure">Why, as the component, net or archive area gave it.</param>
public sealed record RouteGatherFailed(Exception Failure) : RouteInstallOutcome;

/// <summary>The transaction ran: committed, failed and rolled back, or refused before writing.</summary>
/// <param name="Outcome">The transaction's outcome.</param>
public sealed record RouteTransactionRan(InstallOutcome Outcome) : RouteInstallOutcome;

/// <summary>"What will happen?": phase 1's check of the install as it would run now, and its preview.</summary>
/// <param name="Check">The blockers and warnings found.</param>
/// <param name="Preview">The seven lists and the lines the window and the log show.</param>
public sealed record RoutePreview(InstallCheck Check, InstallPreview Preview);
