using SecondLight.Core.Components;
using SecondLight.Core.Install;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// Every route installed through <see cref="RouteInstaller"/> over the games that change its plan, in one pass per game:
/// the preview is the install it describes (install.md, "The 'what will happen?' preview"), and the game's own files
/// survive the install and its uninstall byte for byte (install.md, "Backups of the game's own files"). The folder holds the
/// game's own files under every name the route touches; the preview asks nothing of the network and writes nothing; what it
/// lists is what the install then does; the uninstall leaves every file's content, attributes and modified time as before,
/// the person's config keys among them.
/// </summary>
[TestClass]
public sealed class RouteInstallEndToEndTests(TestContext testContext)
{
    private static GatherBed _gather = null!;

    // Every route a Direct3D 12 game takes, each switched to from the one before, back to the first.
    private static readonly RouteId[] _chain =
        [RouteId.Native, RouteId.OptiScaler, RouteId.Feeder, RouteId.Standalone, RouteId.Uplift, RouteId.Bridge, RouteId.Renodx, RouteId.Upstream, RouteId.Native];

    private CancellationToken Ct => testContext.CancellationToken;

    [ClassInitialize]
    public static void Serve(TestContext context) => _gather = RouteInstallBeds.Everything(context);

    [ClassCleanup]
    public static void StopServing() => _gather.Dispose();

    [TestMethod]
    [DynamicData(nameof(RouteInstallRows.Installs), typeof(RouteInstallRows))]
    public async Task The_preview_is_what_the_install_does_and_the_games_own_files_survive_it_and_its_uninstall(string shape, RouteId route)
    {
        using PlanBed bed = AgreementShapes.Of(shape);
        using GameTree? store = bed.OwnStore();
        ComponentRun run = await PlantAsync(bed, route);
        Untouched untouched = new(bed, _gather);

        RoutePreview preview = await bed.PreviewAsync(_gather, route, Ct);
        untouched.AssertSame("the preview");
        RouteInstallOutcome outcome = await bed.InstallAsync(_gather, route, Ct, run);

        untouched.AssertAsPreviewed(preview, outcome);
        await untouched.AssertUninstallLeavesItAsync(Ct);
    }

    [TestMethod]
    public async Task The_games_own_files_survive_a_chain_of_route_switches_and_the_uninstall_at_its_end()
    {
        using PlanBed bed = AgreementShapes.Of(AgreementShapes.Direct3D12);
        ComponentRun run = await PlantAsync(bed, [.. _chain.Distinct()]);
        Untouched before = new(bed, _gather);

        foreach (RouteId route in _chain)
        {
            _ = await bed.CommitAsync(_gather, route, Ct, run);
        }

        await before.AssertUninstallLeavesItAsync(Ct);
    }

    // Gives the bed its layer folder, then plants the game's own files under every name routes place or edit in its folder,
    // read from their plans gathered in a new run: the run returned, which the installs go on in.
    private async Task<ComponentRun> PlantAsync(PlanBed bed, params RouteId[] routes)
    {
        bed.WithLayerFolder();
        ComponentRun run = _gather.Components.Runs.Next(Ct);
        List<string> touched = [];
        foreach (RouteId route in routes)
        {
            touched.AddRange(await bed.TouchedAsync(_gather, run, route, Ct));
        }

        _ = bed.Tree.Add(OwnFiles.Under(bed, touched.Distinct(StringComparer.OrdinalIgnoreCase)));
        return run;
    }

}

/// <summary>The end-to-end tests' rows, derived from the plans so that no plan a game changes slips past.</summary>
internal static class RouteInstallRows
{
    /// <summary>
    /// Every route over the games whose plan for it differs from every other game's: each route but remix over the games of
    /// <see cref="AgreementShapes.Games"/>, remix over the Remix games, one game kept per plan as it places the cached files
    /// over the bare folder. Every row installs: none is refused.
    /// </summary>
    public static IEnumerable<object[]> Installs { get; } = DistinctPlansAsync().GetAwaiter().GetResult();

    // Each route with the first game of every distinct plan it makes, in the order the games are listed. It reads none of this
    // class's statics: a continuation that did would wait on the initializer, which waits on the continuation.
    private static async Task<object[][]> DistinctPlansAsync()
    {
        List<object[]> rows = [];
        foreach ((RouteId route, IEnumerable<string> games) in AgreementShapes.Routes.Select(route => (route, AgreementShapes.Games)).Append((RouteId.Remix, AgreementShapes.RemixGames)))
        {
            HashSet<string> plans = [with(StringComparer.Ordinal)];
            foreach (string shape in games)
            {
                using PlanBed bed = AgreementShapes.Of(shape);
                if (plans.Add(Signature(await bed.PlanAsync(CancellationToken.None, route: route))))
                {
                    rows.Add([shape, route]);
                }
            }
        }

        return [.. rows];
    }

    // A plan as what it installs: its components, and each step with its path and, for a file, the component's file it
    // places (the last two names of its cached path: the component and the file), not the bytes placed.
    private static string Signature(InstallPlan plan) =>
        string.Join(", ", plan.Header.Components.Keys.Order(StringComparer.Ordinal)) + "\n" + plan.Lines() + "\n" + string.Join("\n", plan.Groups.SelectMany(group => group.Steps).OfType<PlaceFile>().Select(Placed));

    // The component's file a step places, or what kind of bytes it writes.
    private static string Placed(PlaceFile place) => place.Source switch
    {
        CachedSource cached => $"{place.Path} from {Path.GetFileName(Path.GetDirectoryName(cached.Path))}/{Path.GetFileName(cached.Path)}",
        FileSource other => $"{place.Path} from {other.GetType().Name}",
    };
}
