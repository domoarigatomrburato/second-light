using SecondLight.Core.Games;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Games;

/// <summary>
/// A plan bed's folder left with an install open by a crash, as the replay beds make one, and the service over that folder and
/// the bed's data folder, as the next run of the tool finds them.
/// </summary>
internal sealed class ServiceCrash : IDisposable
{
    private readonly PlanBed _plan;

    private ServiceCrash(PlanBed plan, ServiceBed service, TreeSnapshot before, GameView game)
    {
        _plan = plan;
        Service = service;
        Before = before;
        Game = game;
    }

    /// <summary>The service over the crashed folder.</summary>
    public ServiceBed Service { get; }

    /// <summary>The folder before the install.</summary>
    public TreeSnapshot Before { get; }

    /// <summary>The game as read after the crash.</summary>
    public GameView Game { get; }

    /// <summary>A fresh install of <paramref name="route"/> crashed after <paramref name="survives"/> changes.</summary>
    public static async Task<ServiceCrash> FreshInstallAsync(TestContext context, RouteId route, int survives)
    {
        CancellationToken cancellationToken = context.CancellationToken;
        PlanBed plan = AgreementShapes.Of(AgreementShapes.Direct3D12);
        ServiceBed service = new(context, plan.Tree.Root, plan.Bed.DataRoot);
        TreeSnapshot before = service.Folder();
        await CrashAsync(plan, service.Gather, route, survives, cancellationToken);
        return new(plan, service, before, await service.ReadAsync(cancellationToken));
    }

    // Gathers route's files, then runs its transaction over plan's folder, crashing after survives changes.
    private static async Task CrashAsync(PlanBed plan, GatherBed gather, RouteId route, int survives, CancellationToken cancellationToken)
    {
        GatheredFiles gathered = (await plan.GatherAsync(gather, gather.Components.Runs.Next(cancellationToken), route, cancellationToken)).Files;
        plan.Bed.Steps = CrashPoints.After(survives);
        _ = await plan.TransactAsync(gathered, route, cancellationToken);
    }

    public void Dispose()
    {
        Service.Dispose();
        _plan.Dispose();
    }
}
