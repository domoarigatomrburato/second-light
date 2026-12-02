using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// Crash-point replay of real route installs (install.md, "Rollback of a partial install"): a fresh install and a route
/// switch, each gathered once, then run over a copy of the folder as it was (survey, plan, transaction) and crashed before
/// every change an uninterrupted run makes (the commit's releases and held-file deletes included), then recovered as the next
/// run does: the folder is as it was before, or as the uninterrupted install left it, never between, and the record (and the
/// registry, when the bed has one) says the same.
/// </summary>
[TestClass]
public sealed class RouteInstallReplayTests(TestContext testContext)
{
    private static GatherBed _gather = null!;

    private CancellationToken Ct => testContext.CancellationToken;

    [ClassInitialize]
    public static void Serve(TestContext context) => _gather = RouteInstallBeds.Everything(context);

    [ClassCleanup]
    public static void StopServing() => _gather.Dispose();

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // The class's bed setup is charged to whichever test runs first, and the runner's times vary up to 4x between runs: the feeder row takes about 1 s on macOS and 1.2 s on the Windows runner.
    [DataRow(AgreementShapes.Direct3D12, RouteId.Native)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.Upstream)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.Bridge)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.Renodx)]
    [DataRow(AgreementShapes.HelperProcess, RouteId.Feeder)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.Standalone)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.OptiScaler)]
    [DataRow(AgreementShapes.Direct3D12, RouteId.Uplift)]
    [DataRow(AgreementShapes.RemixBelowBin, RouteId.Remix)]
    [DataRow(AgreementShapes.RemixSwapped, RouteId.Remix)]
    [DataRow(AgreementShapes.Mfg, RouteId.Native)]
    public async Task A_crash_at_any_change_of_a_fresh_install_is_recovered_to_nothing_or_the_install(string shape, RouteId route)
    {
        using PlanBed bed = AgreementShapes.Of(shape);
        using GameTree? store = bed.OwnStore();
        _ = bed.Tree.Add(OwnFiles.Under(bed, []));

        _ = await ReplayFromAsync(bed, route);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // The class's bed setup is charged to whichever test runs first, and the runner's times vary up to 4x between runs: feeder to standalone takes about 2.4 s on macOS and 3.1 s on the Windows runner.
    [DataRow(RouteId.Native, RouteId.OptiScaler)]
    [DataRow(RouteId.OptiScaler, RouteId.Feeder)]
    [DataRow(RouteId.Feeder, RouteId.Standalone)]
    [DataRow(RouteId.Standalone, RouteId.Uplift)]
    [DataRow(RouteId.Uplift, RouteId.Bridge)]
    [DataRow(RouteId.Bridge, RouteId.Renodx)]
    [DataRow(RouteId.Renodx, RouteId.Upstream)]
    [DataRow(RouteId.Upstream, RouteId.Native)]
    public async Task A_crash_at_any_change_of_a_route_switch_is_recovered_to_the_previous_route_or_the_new_one(RouteId from, RouteId to)
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        _ = bed.Tree.Add(OwnFiles.Under(bed, ["dxgi.dll", "nvngx_dlss.dll", "d3dcompiler_47.dll"]));
        _ = await bed.CommitAsync(_gather, from, Ct);

        _ = await ReplayFromAsync(bed, to);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)] // The class's bed setup is charged to whichever test runs first, and the runner's times vary up to 4x between runs: about 1.2 s on macOS and 1.6 s on the Windows runner.
    public async Task A_crash_at_any_change_of_a_switch_releasing_a_graphics_preference_at_commit_is_recovered_to_one_route()
    {
        // Uplift sets the preference of its helper too, which native releases once it commits. The registry names the bed's
        // own program, so each crash point builds its bed anew.
        Ends ends = await ReplayEveryChangeAsync(
            async () =>
            {
                PlanBed bed = new PlanBed().WithTwoCards();
                bed.WithLayerFolder();
                _ = await bed.CommitAsync(_gather, RouteId.Uplift, Ct);
                return bed;
            },
            RouteId.Native);

        Assert.Contains("Game.exe", ends.After.Registry);
    }

    [TestMethod]
    public async Task A_crash_at_any_change_of_an_install_registering_the_vulkan_layer_is_recovered_to_no_layer_or_the_installed_one()
    {
        // The registration names the bed's own manifest, so each crash point builds its bed anew.
        Ends ends = await ReplayEveryChangeAsync(
            () =>
            {
                PlanBed bed = AgreementShapes.Of(AgreementShapes.Vulkan);
                bed.WithLayerFolder();
                return Task.FromResult(bed);
            },
            RouteId.Bridge);

        Assert.Contains("ReShade64.json", ends.After.Registry);
        Assert.Contains("ReShade64.dll", ends.After.Layers);
    }

    // Replays route over copies of template, which holds no shared registration.
    private Task<Ends> ReplayFromAsync(PlanBed template, RouteId route) => ReplayEveryChangeAsync(() => Task.FromResult(template.Clone()), route);

    // Gathers route once over a bed from build, counts the changes an uninterrupted install makes over another, then crashes a
    // new one before each.
    private async Task<Ends> ReplayEveryChangeAsync(Func<Task<PlanBed>> build, RouteId route)
    {
        GatheredFiles gathered;
        using (PlanBed first = await build())
        {
            gathered = (await first.GatherAsync(_gather, _gather.Components.Runs.Next(Ct), route, Ct)).Files;
        }

        Ends ends = await Ends.OfAsync(await build(), gathered, route, Ct);
        for (int survives = 0; survives < ends.Changes; survives++)
        {
            using PlanBed bed = await build();
            ReplayedState start = await ReplayedState.OfAsync(bed, Ct);
            bed.Bed.Steps = CrashPoints.After(survives);
            _ = await bed.TransactAsync(gathered, route, Ct);

            _ = await bed.Bed.RecoverAsync(Ct);

            await ends.AssertOneOfAsync(start, bed, $"{route.Id()}, a crash after {survives} of {ends.Changes} changes", Ct);
        }

        return ends;
    }
}

/// <summary>
/// A bed's folder, record, registry and layer files, compared across beds: the programs, manifests and registry values with the
/// bed's folders named alike.
/// </summary>
/// <param name="Folder">The game folder.</param>
/// <param name="Record">The record, its graphics preferences' programs and its layers' manifests named alike; null when there is none.</param>
/// <param name="Registry">The current user's registry as <see cref="FakeUserRegistry.Snapshot"/> gives it, named alike; empty without one.</param>
/// <param name="Layers">The layer folder's files, each with its hash, one per line; empty without one.</param>
internal sealed record ReplayedState(TreeSnapshot Folder, InstallRecord? Record, string Registry, string Layers)
{
    /// <summary>The state <paramref name="bed"/> is in now.</summary>
    public static async Task<ReplayedState> OfAsync(PlanBed bed, CancellationToken cancellationToken)
    {
        string Alike(string text) => text.Replace(bed.Tree.Root, "<game>", StringComparison.OrdinalIgnoreCase).Replace(bed.Bed.DataRoot, "<data>", StringComparison.OrdinalIgnoreCase);
        GraphicsPreferenceEdit[] Programs(IEnumerable<GraphicsPreferenceEdit> edits) => [.. edits.Select(edit => edit with { Program = Alike(edit.Program) })];
        LayerRegistration[] Manifests(IEnumerable<LayerRegistration> registrations) => [.. registrations.Select(registration => registration with { Manifest = Alike(registration.Manifest) })];
        InstallRecord? record = (await bed.Bed.FindAsync(cancellationToken))?.Record;
        return new(
            bed.Bed.Snapshot(),
            record is null ? null : record with
            {
                GraphicsPreferences = Programs(record.GraphicsPreferences),
                Registrations = Manifests(record.Registrations),
                Releasing = record.Releasing is { } releasing ? releasing with { GraphicsPreferences = Programs(releasing.GraphicsPreferences), Registrations = Manifests(releasing.Registrations) } : null,
            },
            bed.Bed.Shared?.User is FakeUserRegistry user ? Alike(user.Snapshot()) : "",
            LayerFiles(bed.Bed.Shared?.LayerFolder));
    }

    // The files in folder, each with its hash, sorted; empty when there is no folder.
    private static string LayerFiles(string? folder)
    {
        if (folder is null || !Directory.Exists(folder))
        {
            return "";
        }

        var files = TreeSnapshot.Of(folder);
        return string.Join("\n", files.Paths.Order(StringComparer.Ordinal).Select(path => $"{path} {files.HashOf(path)}"));
    }
}

/// <summary>The two states a crashed install may be recovered to: as before it, and as it left the folder run uninterrupted.</summary>
/// <param name="After">The state the uninterrupted install left.</param>
/// <param name="Written">The files it added or changed.</param>
/// <param name="Changes">How many changes it made, record saves and registry values included.</param>
internal sealed record Ends(ReplayedState After, IReadOnlyList<string> Written, int Changes)
{
    /// <summary>The ends of an install of <paramref name="route"/> over <paramref name="gathered"/> on <paramref name="bed"/>, which it disposes, run uninterrupted.</summary>
    public static async Task<Ends> OfAsync(PlanBed bed, GatheredFiles gathered, RouteId route, CancellationToken cancellationToken)
    {
        using (bed)
        {
            TreeSnapshot before = bed.Bed.Snapshot();
            int changes = await CrashReplays.ChangesAsync(bed.Bed, async () => Assert.IsInstanceOfType<InstallCommitted>(await bed.TransactAsync(gathered, route, cancellationToken)));
            ReplayedState after = await ReplayedState.OfAsync(bed, cancellationToken);
            TreeChange change = before.Change(after.Folder);
            Assert.IsGreaterThan(0, changes);
            return new(after, [.. change.Added, .. change.Changed], changes);
        }
    }

    /// <summary>
    /// Fails the test, saying <paramref name="at"/>, unless <paramref name="bed"/> is as it was at <paramref name="start"/> or as
    /// the uninterrupted install left its bed: the files written may carry a new modified time, and so may the files edited in
    /// place.
    /// </summary>
    public async Task AssertOneOfAsync(ReplayedState start, PlanBed bed, string at, CancellationToken cancellationToken)
    {
        ReplayedState now = await ReplayedState.OfAsync(bed, cancellationToken);
        if (start.Folder.Difference(now.Folder, OwnFiles.EditedInPlace) is null && start.Registry == now.Registry && start.Layers == now.Layers)
        {
            Assert.AreEqual(start.Record is null, now.Record is null, $"{at}: back as before, a record on one side only");
            if (start.Record is not null)
            {
                FullRecord.AssertSame(start.Record, now.Record!);
            }

            return;
        }

        TreeChange change = After.Folder.Change(now.Folder, [.. Written, .. OwnFiles.EditedInPlace, "Game.exe"]);
        Assert.AreEqual("", string.Join(", ", [.. change.Added, .. change.Removed, .. change.Changed.Except([RecordNames.InstallRecord])]), $"{at}: neither as before nor as installed");
        Assert.AreEqual(After.Registry, now.Registry, $"{at}: the files installed, the registry not");
        Assert.AreEqual(After.Layers, now.Layers, $"{at}: the files installed, the layer files not");
        Assert.IsNotNull(now.Record, $"{at}: the files installed, no record");
        FullRecord.AssertSame(After.Record!, now.Record);
    }
}
