using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>A DLSS 5 install on an update bed's game, through the service as the window runs it.</summary>
internal static class UpdateStacks
{
    /// <summary>Installs the bridge route, which keeps the game's own <c>nvngx_dlss.dll</c> beside the executable when <paramref name="keepGameDlss"/>, and places its own build there otherwise.</summary>
    public static async Task InstallBridgeAsync(UpdateBed bed, bool keepGameDlss, CancellationToken cancellationToken)
    {
        GameView view = await bed.Service.Service().ReadFolderAsync(bed.Root, cancellationToken);
        RouteInstallOutcome outcome = await bed.Service.Service().InstallAsync(
            new() { Game = view, Route = RouteId.Bridge, Settings = RouteSettings.Default with { KeepGameDlss = keepGameDlss } },
            null,
            null,
            cancellationToken);
        Assert.IsInstanceOfType<InstallCommitted>((outcome as RouteTransactionRan)?.Outcome, RouteOutcomes.Said(outcome));
    }

    /// <summary>Removes the DLSS 5 install, which the test expects to finish.</summary>
    public static async Task UninstallAsync(UpdateBed bed, CancellationToken cancellationToken)
    {
        UninstallOutcome outcome = await bed.NewService().UninstallAsync(await bed.GameAsync(), null, cancellationToken);
        Assert.IsInstanceOfType<UninstallFinished>(outcome, outcome.ToString());
    }

    /// <summary>Removes the DLSS 5 install while nothing may change in the folder at <paramref name="relative"/>, Ctrl+C pressed as it waits on a held file.</summary>
    public static async Task<UninstallCancelledException> CancelledUninstallAsync(UpdateBed bed, string relative, CancellationToken cancellationToken)
    {
        GameEntry game = await bed.GameAsync();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bed.Waiting = cancel.Cancel;
        return await bed.DeniedAsync(
            relative,
            denied => Assert.ThrowsExactlyAsync<UninstallCancelledException>(() => denied.NewService().UninstallAsync(game, null, cancel.Token)));
    }
}
