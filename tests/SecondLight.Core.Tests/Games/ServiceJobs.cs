using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;

namespace SecondLight.Core.Tests.Games;

/// <summary>The jobs a test runs through a service bed, each through a new service, with the default settings.</summary>
internal static class ServiceJobs
{
    /// <summary>Installs <paramref name="route"/> into the game <paramref name="view"/> shows.</summary>
    public static Task<RouteInstallOutcome> InstallAsync(this ServiceBed bed, GameView view, RouteId route, CancellationToken cancellationToken) =>
        bed.Service().InstallAsync(new() { Game = view, Route = route }, null, null, cancellationToken);

    /// <summary>Installs <paramref name="route"/> into the game <paramref name="view"/> shows through <paramref name="service"/>.</summary>
    public static Task<RouteInstallOutcome> InstallAsync(this GameService service, GameView view, RouteId route, CancellationToken cancellationToken) =>
        service.InstallAsync(new() { Game = view, Route = route }, null, null, cancellationToken);

    /// <summary>Installs <paramref name="route"/> into the game <paramref name="view"/> shows through <paramref name="service"/>, its downloads reported to <paramref name="downloads"/>.</summary>
    public static Task<RouteInstallOutcome> InstallAsync(this GameService service, GameView view, RouteId route, IProgress<DownloadProgress> downloads, CancellationToken cancellationToken) =>
        service.InstallAsync(new() { Game = view, Route = route }, downloads, null, cancellationToken);

    /// <summary>The preview of <paramref name="route"/> for the game <paramref name="view"/> shows.</summary>
    public static Task<RoutePreview> PreviewAsync(this ServiceBed bed, GameView view, RouteId route, CancellationToken cancellationToken) =>
        bed.Service().PreviewAsync(new() { Game = view, Route = route }, cancellationToken);

    /// <summary>Installs <paramref name="route"/>, which the test expects to commit, and reads the game again.</summary>
    public static async Task<GameView> CommitAsync(this ServiceBed bed, RouteId route, CancellationToken cancellationToken)
    {
        RouteInstallOutcome outcome = await bed.InstallAsync(await bed.ReadAsync(cancellationToken), route, cancellationToken);
        Assert.IsInstanceOfType<InstallCommitted>((outcome as RouteTransactionRan)?.Outcome, RouteOutcomes.Said(outcome));
        return await bed.ReadAsync(cancellationToken);
    }

    /// <summary>Uninstalls the game as read now, which the test expects to remove everything.</summary>
    public static async Task UninstallAsync(this ServiceBed bed, CancellationToken cancellationToken) =>
        _ = await bed.UninstallAsync((await bed.ReadAsync(cancellationToken)).Entry, cancellationToken);

    /// <summary>Uninstalls <paramref name="game"/>, which the test expects to remove everything: what it did.</summary>
    public static async Task<UninstallFinished> UninstallAsync(this ServiceBed bed, GameEntry game, CancellationToken cancellationToken)
    {
        UninstallOutcome outcome = await bed.Service().UninstallAsync(game, null, cancellationToken);
        Assert.IsTrue(outcome is UninstallFinished { Complete: true }, outcome.ToString());
        return (UninstallFinished)outcome;
    }
}
