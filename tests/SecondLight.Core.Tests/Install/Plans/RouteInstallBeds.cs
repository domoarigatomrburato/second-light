using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Routes;
using SecondLight.Core.Tests.Components;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>The gather bed every route's install over a plan bed's folder gathers from.</summary>
internal static class RouteInstallBeds
{
    /// <summary>The newest <c>renodx-dlss5</c> build the mirror lists.</summary>
    public static readonly byte[] Renodx = GatherFiles.Dll("Krish's renodx-dlss5");

    /// <summary>
    /// <paramref name="bed"/> serving the usual mirror with Krish's add-on, NVIDIA's own latest release out of reach: what the
    /// native route gathers, and the bridge route with its own releases served.
    /// </summary>
    public static GatherBed Lean(GatherBed bed) =>
        bed.Mirror([.. GatherBed.UsualRows, ("renodx-dlss5-5.0", KnownFiles.RenodxAddon, Renodx)]).NvidiaUnreachable();

    /// <summary>
    /// The gather bed serving every component any route installs: the usual mirror under a newer <c>nvngx_dlssnr.dll</c> build for
    /// RTX 30, 40 and 50, with Krish's add-on (and the build OpenGL pins) and ShortFuse's, frame generation, and every release
    /// the routes take, the Remix runtime swap's and RTX 40 multi-frame generation's among them. NVIDIA's own latest release
    /// cannot be reached, so the runtimes come from the mirror.
    /// </summary>
    public static GatherBed Everything(TestContext context)
    {
        GatherBed bed = new(context);
        _ = bed.Mirror(
        [
            ("dlssnr-310.9.17", KnownFiles.NeuralRendering, GatherFiles.Dlssnr(86, 89, 120)),
            .. GatherBed.UsualRows,
            ShaderRouteSources.DlssgRow,
            ("renodx-dlss5-5.0", KnownFiles.RenodxAddon, Renodx),
            ("renodx-dlss5-4.60", KnownFiles.RenodxAddon, GatherFiles.Dll("Krish's renodx-dlss5 4.60, pinned for OpenGL")),
            ("renodx-dlss-SF-310.8.SF", KnownFiles.ShortFuseAddon, GatherFiles.Dll("ShortFuse's renodx-dlss")),
        ]);
        return bed.NvidiaUnreachable().Upstream().Bridge().Dxvk().Reframework().OptiScaler().Uplift().RemixRuntime().Mfg().AsiLoader()
            .Feeder().Headers().Lumenite().Vort().Standalone();
    }
}

/// <summary>
/// The install as one call (<see cref="RouteInstaller"/>) on a plan bed's folder, its components gathered from a gather bed's
/// network: what M7 builds once per job.
/// </summary>
internal static class RouteInstalls
{
    /// <summary>
    /// The installer over <paramref name="bed"/>'s folder, its checks and its transaction (with the bed's write steps, seam and
    /// shared places as they are now), gathering on <paramref name="gather"/>'s network in <paramref name="run"/>.
    /// </summary>
    public static RouteInstaller Installer(this PlanBed bed, GatherBed gather, ComponentRun run) => new(new RoutePhases(
        bed.Bed.Records(),
        bed.Refusal.Refusals(),
        bed.Bed.Transaction(),
        gather.Gather(run),
        gather.Components.Cache,
        bed.SystemFolder));

    /// <summary>The preview of <paramref name="route"/> through a new installer.</summary>
    public static async Task<RoutePreview> PreviewAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken) =>
        await bed.Installer(gather, gather.Components.Runs.Next(cancellationToken)).PreviewAsync(await bed.RequestAsync(route, cancellationToken), cancellationToken);

    /// <summary>Installs <paramref name="route"/> through a new installer, as M7 does, in <paramref name="run"/> (a new one by default).</summary>
    public static async Task<RouteInstallOutcome> InstallAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken, ComponentRun? run = null) =>
        await bed.Installer(gather, run ?? gather.Components.Runs.Next(cancellationToken)).InstallAsync(await bed.RequestAsync(route, cancellationToken), null, null, cancellationToken);

    /// <summary>The gather on <paramref name="gather"/>'s network in <paramref name="run"/>.</summary>
    public static PlanGather Gather(this GatherBed gather, ComponentRun run) => new(run, gather.Components.Files, NullLogger.Instance);
}

/// <summary>Installs set up to stop at a check: a game the library found elsewhere, a drive short of room.</summary>
internal static class RouteInstallStops
{
    /// <summary>The lean gather bed with the bridge's releases, its ReShade setup holding a 64-bit layer manifest that is not one.</summary>
    public static GatherBed BrokenLayerManifest(TestContext context) => RouteInstallBeds.Lean(new GatherBed(context, manifest64: "{}"u8.ToArray())).Bridge();

    /// <summary>The lean gather bed whose bridge's newest release GitHub's API answers with something that is not release data.</summary>
    public static GatherBed MalformedBridgeRelease(TestContext context)
    {
        GatherBed bed = RouteInstallBeds.Lean(new GatherBed(context));
        bed.Components.Server.Answer(ComponentsBed.Api(ComponentRepositories.Bridge, "/latest"), System.Net.HttpStatusCode.OK, "{ not json");
        return bed;
    }

    /// <summary>Installs <paramref name="route"/> through a new installer for a game whose executable the library found at <paramref name="executable"/>.</summary>
    public static async Task<RouteInstallOutcome> InstallFromAsync(this PlanBed bed, GatherBed gather, RouteId route, string executable, CancellationToken cancellationToken)
    {
        RouteInstallRequest request = await bed.RequestAsync(route, cancellationToken);
        return await bed.Installer(gather, gather.Components.Runs.Next(cancellationToken)).InstallAsync(request with { Game = request.Game with { Executable = bed.Tree.PathOf(executable) } }, null, null, cancellationToken);
    }

    /// <summary>
    /// Leaves the game's drive room for what the preview of <paramref name="route"/> weighs (its files not gathered yet) and the
    /// record's margin, and no more: the gathered files' real bytes do not fit.
    /// </summary>
    public static async Task LeaveRoomForThePreviewAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken)
    {
        RoutePreview preview = await bed.PreviewAsync(gather, route, cancellationToken);
        bed.Refusal.Drive = new("G:", (2 * InstallRecords.MaxBytes) + Written(preview.Check.Resolved!));
    }

    // The bytes resolved writes into the game folder.
    private static long Written(ResolvedInstall resolved) => resolved.Changes.OfType<WriteFile>().Sum(write => write.Facts.Size);
}

/// <summary>Installs the library refuses on its own, and installs another program interferes with.</summary>
internal static class RouteInstallTwists
{
    /// <summary>The library's verdict on a protected game whose bitness it could not read, as the check's line.</summary>
    public static string ProtectedVerdict => $"Game: {RouteRefusals.Unsupported(Texts.Text("GameUnsupportedProtected")).Text}";

    /// <summary>
    /// The preview, then the install, of <paramref name="route"/> through one installer on a protected game whose bitness the
    /// library could not read: what phase 1 refused with in each, as the check's lines.
    /// </summary>
    public static async Task<string[]> PreviewThenInstallProtectedAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken)
    {
        RouteInstallRequest request = Protected(await bed.RequestAsync(route, cancellationToken));
        RouteInstaller installer = bed.Installer(gather, gather.Components.Runs.Next(cancellationToken));
        RoutePreview preview = await installer.PreviewAsync(request, cancellationToken);
        RouteInstallOutcome outcome = await installer.InstallAsync(request, null, null, cancellationToken);
        return [preview.Check.Lines(), RouteOutcomes.FirstRefusal(outcome)?.Lines() ?? RouteOutcomes.Said(outcome)];
    }

    // request for its game as the library reads a protected one whose bitness it could not read.
    private static RouteInstallRequest Protected(RouteInstallRequest request) => request with { Game = request.Game with { Protected = true, Bitness = null } };

    /// <summary>Installs <paramref name="route"/> through a new installer while another program writes a record that is not one as the downloads report progress.</summary>
    public static async Task<RouteInstallOutcome> InstallBreakingTheRecordAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken) =>
        await bed.Installer(gather, gather.Components.Runs.Next(cancellationToken))
            .InstallAsync(await bed.RequestAsync(route, cancellationToken), new RecordBreaker(bed.Tree.PathOf(RecordNames.InstallRecord)), null, cancellationToken);
}

/// <summary>Another program writing a record that is not one at <paramref name="path"/> whenever a download reports progress.</summary>
internal sealed class RecordBreaker(string path) : IProgress<DownloadProgress>
{
    public void Report(DownloadProgress value) => File.WriteAllText(path, "not a record");
}

/// <summary>How a test reads a route install's outcome.</summary>
internal static class RouteOutcomes
{
    /// <summary>Installs <paramref name="route"/> in <paramref name="run"/> (a new one by default), which the test expects to commit.</summary>
    public static async Task<InstallCommitted> CommitAsync(this PlanBed bed, GatherBed gather, RouteId route, CancellationToken cancellationToken, ComponentRun? run = null)
    {
        RouteInstallOutcome outcome = await bed.InstallAsync(gather, route, cancellationToken, run);
        return outcome is RouteTransactionRan { Outcome: InstallCommitted committed } ? committed : throw new AssertFailedException($"{route.Id()} did not commit: {Said(outcome)}");
    }

    /// <summary>The blocker phase 1 refused with, when it refused with one.</summary>
    public static BlockerKind? RefusedAs(RouteInstallOutcome outcome) => FirstRefusal(outcome)?.Blockers.Single().Kind;

    /// <summary>The check after the gather refused with; null when it did not refuse.</summary>
    public static InstallCheck? GatheredRefusal(RouteInstallOutcome outcome) => outcome is RouteRefused { AfterGather: true } refused ? refused.Check : null;

    /// <summary>The check phase 1 refused with; null when it did not refuse.</summary>
    public static InstallCheck? FirstRefusal(RouteInstallOutcome outcome) => outcome is RouteRefused { AfterGather: false } refused ? refused.Check : null;

    /// <summary>The kind of component failure the gather stopped with, when it stopped with one.</summary>
    public static ComponentFailure? GatherFailure(RouteInstallOutcome outcome) => ((outcome as RouteGatherFailed)?.Failure as ComponentException)?.Reason;

    /// <summary>The message a test fails with when an install ended as <paramref name="outcome"/>.</summary>
    public static string Said(RouteInstallOutcome outcome) => outcome switch
    {
        RouteRefused { AfterGather: false } refused => "refused: " + refused.Check.Lines(),
        RouteRefused refused => "refused after the gather: " + refused.Check.Lines(),
        RouteGatherFailed failed => "the gather failed: " + failed.Failure,
        RouteTransactionRan { Outcome: InstallFailed failed } => "failed: " + failed.Note,
        _ => outcome.ToString(),
    };
}

/// <summary>What a plan bed asks a <see cref="RouteInstaller"/> for: the request, and the person's own frame generation store.</summary>
internal static class RouteRequests
{
    /// <summary>
    /// The request to install <paramref name="route"/> with the bed's settings, its facts read with the folder's record as it is
    /// now: the library's game agreeing with them, the route offered alone and usable unless the bed offers others.
    /// </summary>
    public static async Task<RouteInstallRequest> RequestAsync(this PlanBed bed, RouteId route, CancellationToken cancellationToken) =>
        bed.InstallRequest(route, await bed.FactsAsync(cancellationToken));

    /// <summary>
    /// The tool's copy of the frame generation files the bed's settings choose, named on the bed as its store; null when they
    /// choose none.
    /// </summary>
    public static GameTree? OwnStore(this PlanBed bed)
    {
        if (bed.Settings.OwnFrameGeneration is not { } files)
        {
            return null;
        }

        var store = GameTree.Of(files.FileNames().Select(name => TreeFile.Bytes(files.StoreFolder() + "/" + name, GameFolders.Dll("the person's " + name))));
        bed.OwnFrameGenerationStore = store.Root;
        return store;
    }

    // The bed's facts, read with the folder's record as it is now.
    private static async Task<RouteFacts> FactsAsync(this PlanBed bed, CancellationToken cancellationToken) =>
        await PlanRuns.WithRuntimesAsync(bed.Facts, bed.Tree, bed.Bed.InstallFolder, await bed.Bed.FindAsync(cancellationToken), cancellationToken);
}

/// <summary>The phases of an install over a plan bed's folder, run apart, and what a test reads from them.</summary>
internal static class RoutePhaseBeds
{
    /// <summary>
    /// The paths of the game folder an install of <paramref name="route"/> places or sets keys in, read from the plan it
    /// gathers in <paramref name="run"/> over the folder as it is, no check run.
    /// </summary>
    public static async Task<string[]> TouchedAsync(this PlanBed bed, GatherBed gather, ComponentRun run, RouteId route, CancellationToken cancellationToken) =>
        Touched((await bed.GatherAsync(gather, run, route, cancellationToken)).Plan);

    /// <summary>What <paramref name="route"/>'s install gathers in <paramref name="run"/> over the folder as it is, and the plan over it, no check run.</summary>
    public static async Task<GatheredPlan> GatherAsync(this PlanBed bed, GatherBed gather, ComponentRun run, RouteId route, CancellationToken cancellationToken)
    {
        RouteInstallRequest request = await bed.RequestAsync(route, cancellationToken);
        return await GatheredPlan.GatherAsync(gather.Gather(run), request, await bed.ReadAsync(request, cancellationToken), null, cancellationToken);
    }

    /// <summary>
    /// The survey, <paramref name="route"/>'s plan over <paramref name="gathered"/> with its patterns expanded, and the
    /// transaction running it: an install whose gather is done, no check run.
    /// </summary>
    public static async Task<InstallOutcome> TransactAsync(this PlanBed bed, GatheredFiles gathered, RouteId route, CancellationToken cancellationToken)
    {
        RouteInstallRequest request = await bed.RequestAsync(route, cancellationToken);
        FolderRead read = await bed.ReadAsync(request, cancellationToken);
        return await bed.Bed.InstallAsync(await PatternExpansion.ExpandAsync(RoutePlans.For(request.Plan(), read.Survey, gathered), gathered, cancellationToken), cancellationToken);
    }

    // The paths plan places files at or sets keys in.
    private static string[] Touched(InstallPlan plan) =>
        [.. plan.Groups.SelectMany(group => group.Steps).Where(step => step is PlaceFile or SetConfigKey).Select(step => step.Path).Distinct(StringComparer.OrdinalIgnoreCase)];

    // The record, the survey and the Agility read of request over the bed's folder.
    private static Task<FolderRead> ReadAsync(this PlanBed bed, RouteInstallRequest request, CancellationToken cancellationToken) =>
        FolderRead.ReadAsync(bed.Bed.Records(), request, bed.SystemFolder, cancellationToken);
}
