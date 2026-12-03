using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Games;
using SecondLight.Core.Install;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>
/// A DLSS 5 install over an update bed's game from a plan of its own, committed through install's transaction: the state a route
/// install leaves for the DLSS update to meet, without fetching or planning a route.
/// </summary>
internal static class Dlss5Plans
{
    /// <summary>The DLSS 5 install's own build of a runtime, which it places over the game's.</summary>
    public static readonly byte[] RouteDlss = UpdateBed.Dll("310.1.0");

    /// <summary>
    /// The DLSS 5 install in the game in <paramref name="folder"/>, its executable beside: <see cref="RouteDlss"/> placed at each
    /// of <paramref name="placed"/>, over the game's file where there is one.
    /// </summary>
    public static async Task InstallAsync(UpdateBed bed, string folder, CancellationToken cancellationToken, params string[] placed)
    {
        InstallOutcome outcome = await Transaction(bed.Service.Host).RunAsync(Plan(folder, placed), null, cancellationToken);
        Assert.IsInstanceOfType<InstallCommitted>(outcome, outcome.ToString());
    }

    /// <summary>The DLSS 5 install in the bed's game, as <see cref="InstallAsync(UpdateBed, string, CancellationToken, string[])"/> makes it.</summary>
    public static Task InstallAsync(UpdateBed bed, CancellationToken cancellationToken, params string[] placed) =>
        InstallAsync(bed, bed.Root, cancellationToken, placed);

    // Install's transaction over the service's records and per-game state.
    private static InstallTransaction Transaction(ServiceHost host) =>
        new(TransactionParts.Real(new(NullLogger<InstallRecords>.Instance, host.Time), host.GameStates, host.Space, host.Processes, host.Time, NullLogger.Instance));

    // The bridge's plan, as a record names it, placing the route's runtime at each path.
    private static InstallPlan Plan(string folder, string[] placed) => new(
        folder,
        folder,
        new PlanHeader("1.0.0-test", ["Game.exe"], Recorded.Replay(RouteId.Bridge), new Dictionary<string, string> { ["component"] = "1.0" }, ["installed bridge"], [], []),
        [new PlanGroup("DLSS 5", [.. placed.Select(path => PlanBeds.Place(path, RouteDlss))])]);
}
