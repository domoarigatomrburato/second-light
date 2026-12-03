using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Components;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.Executables;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The installer as the app builds it, from its own pieces, with no test's write points or shared places.</summary>
[TestClass]
public sealed class RouteInstallerTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_installer_built_from_the_apps_own_pieces_installs_a_route()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = RouteInstallBeds.Lean(new GatherBed(testContext));

        RouteInstallOutcome outcome = await bed.InstallAsAppAsync(gather, RouteId.Native, Ct);

        Assert.IsTrue(outcome is RouteTransactionRan { Outcome: InstallCommitted }, RouteOutcomes.Said(outcome));
    }

    [TestMethod]
    public async Task An_agility_sdk_this_windows_lacks_is_read_from_the_executable_and_said_by_the_preview()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        using GatherBed gather = new(testContext);
        AgilityFiles.Plant(bed, requested: 717, system: 614);

        RoutePreview preview = await bed.PreviewAsync(gather, RouteId.Native, Ct);

        Assert.StartsWith("Game.exe asks Windows for the Direct3D 12 Agility SDK version 717", preview.Check.Warnings.Single());
    }
}

/// <summary>An executable asking Windows for an Agility SDK, and Windows' own runtime.</summary>
internal static class AgilityFiles
{
    /// <summary>Makes the bed's <c>Game.exe</c> ask for version <paramref name="requested"/>, which it does not ship, on a Windows with <paramref name="system"/>.</summary>
    public static void Plant(PlanBed bed, uint requested, uint system)
    {
        File.WriteAllBytes(bed.Tree.PathOf("Game.exe"), AgilityPes.Requesting(requested, @".\D3D12\").ToBytes());
        File.WriteAllBytes(Path.Join(bed.SystemFolder, "D3D12Core.dll"), AgilityPes.SystemCore(system).ToBytes());
    }
}

/// <summary>The installer as the app builds it, over a plan bed's fakes for what it asks Windows, and the real disk.</summary>
internal static class AppInstallers
{
    /// <summary>Installs <paramref name="route"/> through an installer built as the app builds it.</summary>
    public static async Task<RouteInstallOutcome> InstallAsAppAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken) =>
        await Over(bed.Refusal, gather.Components, gather.Components.Runs.Next(cancellationToken), bed.SystemFolder)
            .InstallAsync(await bed.RequestAsync(route, cancellationToken), null, null, cancellationToken);

    private static RouteInstaller Over(RefusalBed bed, ComponentsBed components, ComponentRun run, string systemFolder)
    {
        InstallRecords records = bed.Bed.Records();
        return new(new RoutePhases(records, Refusals(bed), Transaction(bed, records), new PlanGather(run, components.Files, NullLogger<PlanGather>.Instance), components.Cache, systemFolder));
    }

    // The checks against the bed's fakes of Windows, with no shared places.
    private static InstallRefusals Refusals(RefusalBed bed) => new(bed.Access, bed.Processes, bed.Space, NullLogger<InstallRefusals>.Instance);

    // The transaction over the bed's state, with no write points or shared places.
    private static InstallTransaction Transaction(RefusalBed bed, InstallRecords records) =>
        new(new TransactionParts(records, bed.Bed.Store, bed.Space, bed.Processes, bed.Bed.Time, NullLogger<InstallTransaction>.Instance, NoWriteSteps.Instance, DiskSeam.Real));
}
