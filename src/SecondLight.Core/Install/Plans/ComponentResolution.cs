using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The resolving half of a gather: each component the route installs resolved to its release and version, with nothing
/// downloaded, and how the gather then fetches it. The gather runs both halves id by id; the staleness check runs only this
/// one, so "what installing again would take" has one set of per-id rules (pins, build choices, the feeder's choice).
/// </summary>
internal sealed class ComponentResolution
{
    // The ids resolved their own way; any other the route needs is resolved by its source's rule (ComponentSources).
    private static readonly FrozenDictionary<string, Func<ComponentResolution, Task<ResolvedComponent>>> _special =
        new Dictionary<string, Func<ComponentResolution, Task<ResolvedComponent>>>(StringComparer.Ordinal)
        {
            [ComponentIds.ReShade] = resolution => resolution._releases.ReShadeAsync(),
            [ComponentIds.Renodx] = resolution => resolution._builds.RenodxAsync(resolution._releases.FeederTagAsync),
            [ComponentIds.RenodxSf] = resolution => resolution._builds.ShortFuseAsync(),
            [ComponentIds.Dlssnr] = resolution => resolution._builds.DlssnrAsync(),
            [ComponentIds.Dlss] = resolution => resolution._builds.DlssAsync(),
            [ComponentIds.Dlssd] = resolution => resolution._builds.RayReconstructionAsync(),
            [ComponentIds.Dlssg] = resolution => resolution._builds.FrameGenerationAsync(),
            [ComponentIds.Feeder] = resolution => resolution._releases.FeederAsync(),
            [ComponentIds.Lumenite] = resolution => resolution._releases.LumeniteAsync(),
            [ComponentIds.OptiScaler] = resolution => resolution._releases.OptiScalerAsync(),
            [ComponentIds.OwnFrameGeneration] = _ => Task.FromResult(ReleaseResolution.OwnFrameGeneration),

            // RTX 40 multi-frame generation is an extra the install carries on without (routes.md, "Frame generation").
            [ComponentIds.Mfg] = resolution => resolution._releases.OptionalAsync(ComponentIds.Mfg),
            [ComponentIds.AsiLoader] = resolution => resolution._releases.OptionalAsync(ComponentIds.AsiLoader),

            // The Remix runtime swap replaces nothing when the mod's runtime has the pass or is ours: the check after the gather
            // refuses only a needed swap whose download failed.
            [ComponentIds.RemixRuntime] = resolution =>
                resolution._releases.OptionalAsync(ComponentIds.RemixRuntime, (gathers, release) => gathers.Releases.RemixRuntimeAsync(release)),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly ReleaseResolution _releases;
    private readonly BuildResolution _builds;

    /// <param name="answers">The sources' answers, each asked once for the gather or the check.</param>
    /// <param name="request">The route, the game and the card, and the person's settings.</param>
    public ComponentResolution(SourceAnswers answers, GatherRequest request)
    {
        Read = ShownSettings.Reset(request.Route, request.Facts, request.Settings);
        _releases = new(answers, request, Read);
        _builds = new(answers, request, Read);
    }

    /// <summary>The settings as the route reads them.</summary>
    public RouteSettings Read { get; }

    /// <summary>
    /// Component <paramref name="id"/> resolved as installing it now would take it, nothing downloaded. An id no rule knows
    /// names no version, and its gather refuses it.
    /// </summary>
    /// <exception cref="ComponentException">A required component could not be resolved, a pin is missing, or a build list is empty.</exception>
    /// <exception cref="NetException">The source could not be asked.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    public Task<ResolvedComponent> ResolveAsync(string id) =>
        _special.TryGetValue(id, out Func<ComponentResolution, Task<ResolvedComponent>>? special) ? special(this) : _releases.ComponentAsync(id);
}

/// <summary>The components resolved from their sources' releases: ReShade's setup, the feeder, OptiScaler, and the rest by their rule.</summary>
/// <param name="answers">The sources' answers.</param>
/// <param name="request">The route, the game and the card, and the person's settings.</param>
/// <param name="read">The settings as the route reads them.</param>
internal sealed class ReleaseResolution(SourceAnswers answers, GatherRequest request, RouteSettings read)
{
    /// <summary>
    /// Component <paramref name="id"/> as its source's rule resolves it, the gather adding the release whole; an id with no rule
    /// names no version, and its gather refuses it.
    /// </summary>
    public async Task<ResolvedComponent> ComponentAsync(string id) =>
        answers.HasRule(id)
            ? Taken(await answers.ComponentAsync(id))
            : new(null, _ => Task.FromException(new ArgumentException($"'{id}' is not resolved here", nameof(id))));

    public async Task<ResolvedComponent> LumeniteAsync() => Taken(await answers.LumeniteAsync());

    public async Task<ResolvedComponent> ReShadeAsync()
    {
        ReShadeInstaller installer = await answers.ReShadeAsync();
        return new(installer.Version.Label, gathers => gathers.Releases.ReShadeAsync(installer));
    }

    /// <summary>The tag of the feeder build the route installs, which the <c>renodx-dlss5</c> pins read; null when it installs none.</summary>
    public async Task<string?> FeederTagAsync() =>
        RouteComponents.For(request.Route, request.Facts, request.Settings).Contains(ComponentIds.Feeder)
            ? (await answers.FeederAsync(read.Feeder)).Tag
            : null;

    public async Task<ResolvedComponent> FeederAsync()
    {
        FeederRelease release = await answers.FeederAsync(read.Feeder);
        return new(release.Version.Label, gathers => gathers.Releases.FeederAsync(release));
    }

    public async Task<ResolvedComponent> OptiScalerAsync()
    {
        OptiScalerRelease release = await answers.OptiScalerAsync(read.OptiScaler);
        return new(release.Version.Label, gathers => gathers.OptiScaler.PackageAsync(release));
    }

    /// <summary>The person's own frame generation files, which name no version: the gather records the set's name.</summary>
    public static ResolvedComponent OwnFrameGeneration { get; } = new(null, gathers => gathers.OptiScaler.OwnFilesAsync());

    /// <summary>
    /// An extra the install carries on without: a source that cannot resolve it is kept as its failure, which the plan says
    /// as a warning. The gather takes it as <see cref="ReleaseGather.OptionalAsync"/> does unless <paramref name="gather"/> says otherwise.
    /// </summary>
    public async Task<ResolvedComponent> OptionalAsync(string id, Func<ComponentGathers, ComponentRelease, Task>? gather = null)
    {
        try
        {
            ComponentRelease release = await answers.ComponentAsync(id);
            return new(release.Version.Label, gathers => gather is null ? gathers.Releases.OptionalAsync(release) : gather(gathers, release));
        }
        catch (Exception failure) when (SourceAnswers.IsUnanswered(failure))
        {
            return new(null, gathers => gathers.Releases.FailAsync(id, failure.Message)) { Unresolved = failure.Message };
        }
    }

    // A release as the gather adds it whole.
    private static ResolvedComponent Taken(ComponentRelease release) => new(release.Version.Label, gathers => gathers.Releases.ComponentAsync(release));
}

/// <summary>The components resolved from the mirror's build lists, NVIDIA's runtimes in front.</summary>
/// <param name="answers">The sources' answers.</param>
/// <param name="request">The route, the game and the card.</param>
/// <param name="read">The settings as the route reads them.</param>
internal sealed class BuildResolution(SourceAnswers answers, GatherRequest request, RouteSettings read)
{
    /// <summary>
    /// The card's build, chosen among candidates read from their downloads: it names no version before the gather fetches
    /// (and is never "behind": the build is per card).
    /// </summary>
    public Task<ResolvedComponent> DlssnrAsync() =>
        Task.FromResult(new ResolvedComponent(null, async gathers => await gathers.Mirror.DlssnrAsync(await answers.CatalogAsync())));

    /// <summary>
    /// The person's own add-on where it is, else the build the pins and the person's label decide, the feeder build installed
    /// beside it among them (<paramref name="feederTag"/>); a pin not listed stops the install.
    /// </summary>
    public async Task<ResolvedComponent> RenodxAsync(Func<Task<string?>> feederTag)
    {
        // The person's own add-on names no version to compare.
        if (read.RenodxFile is { } own)
        {
            return new(null, gathers => gathers.Mirror.OwnRenodxAsync(own));
        }

        string? feeder = await feederTag();
        BuildCatalog catalog = await answers.CatalogAsync();
        RenodxDecision decision = RenodxPins.Decide(new(read.RenodxLabel, false, request.Facts.Gpu?.Driver, request.Facts.Api, feeder));
        PickedBuild picked = RenodxPins.Pick(catalog, decision);
        return new(picked.Entry.Label, gathers => gathers.Mirror.RenodxAsync(decision, picked, catalog));
    }

    /// <summary>On the renodx route, ShortFuse's newest build, with no choice.</summary>
    public async Task<ResolvedComponent> ShortFuseAsync()
    {
        BuildCatalog catalog = await answers.CatalogAsync();
        PickedBuild picked = catalog.Pick(BuildFamily.RenodxSf, null);
        return new(picked.Entry.Label, gathers => gathers.Mirror.ShortFuseAsync(picked, catalog));
    }

    public Task<ResolvedComponent> DlssAsync() => RuntimeAsync(BuildFamily.Dlss, read.DlssLabel, (gathers, pick) => gathers.Runtimes.DlssAsync(pick));

    public Task<ResolvedComponent> RayReconstructionAsync() =>
        RuntimeAsync(BuildFamily.Dlssd, read.RayReconstructionLabel, (gathers, pick) => gathers.Runtimes.RayReconstructionAsync(pick));

    public Task<ResolvedComponent> FrameGenerationAsync() => RuntimeAsync(BuildFamily.Dlssg, null, (gathers, pick) => gathers.Runtimes.FrameGenerationAsync(pick));

    // A runtime's build as its family's list picks it; a family the list does not hold is no build, which the gather says
    // its own way (a required runtime stops, an optional one is skipped).
    private async Task<ResolvedComponent> RuntimeAsync(BuildFamily family, string? label, Func<ComponentGathers, RuntimePick, Task> gather)
    {
        BuildCatalog catalog = await answers.CatalogAsync();
        try
        {
            PickedBuild picked = catalog.Pick(family, label);
            return new(picked.Entry.Label, gathers => gather(gathers, new(family, label, catalog, picked, null)))
            {
                Fallbacks = [.. catalog.Candidates(picked).Skip(1).Select(entry => entry.Label)],
            };
        }
        catch (ComponentException unlisted) when (unlisted.Reason == ComponentFailure.BuildListUnavailable)
        {
            return new(null, gathers => gather(gathers, new(family, label, catalog, null, unlisted.Message))) { Unresolved = unlisted.Message };
        }
    }
}

/// <summary>A component resolved before anything is fetched.</summary>
/// <param name="Label">
/// The version installing it now records; null when it names no version (the card's <c>nvngx_dlssnr.dll</c>, the person's own
/// files, an id no rule knows) or could not be resolved (<see cref="Unresolved"/> set).
/// </param>
/// <param name="GatherAsync">How the gather fetches and records it.</param>
internal sealed record ResolvedComponent(string? Label, Func<ComponentGathers, Task> GatherAsync)
{
    /// <summary>Why it could not be resolved, for a component the gather carries on without; null when it was.</summary>
    public string? Unresolved { get; init; }

    /// <summary>
    /// The versions the gather records instead when the one picked cannot be fetched (a runtime's next build): an install
    /// holding one of them is as current as installing again can make it.
    /// </summary>
    public IReadOnlyList<string> Fallbacks { get; init; } = [];
}

/// <summary>A runtime's build as its family's list picked it, before any download.</summary>
/// <param name="Family">The runtime's family.</param>
/// <param name="Label">The person's build label; null for the newest.</param>
/// <param name="Catalog">The build lists picked from.</param>
/// <param name="Picked">The build picked; null when the list holds none of the family.</param>
/// <param name="Unlisted">Why the list holds none; null when it picked one.</param>
internal sealed record RuntimePick(BuildFamily Family, string? Label, BuildCatalog Catalog, PickedBuild? Picked, string? Unlisted);

/// <summary>Each part of a gather, over the settings as the route reads them.</summary>
internal sealed record ComponentGathers(ReleaseGather Releases, MirrorGather Mirror, RuntimeGather Runtimes, OptiScalerGather OptiScaler)
{
    /// <summary>The parts of one gather for <paramref name="request"/>, fetching through <paramref name="fetch"/>.</summary>
    public static ComponentGathers Of(ComponentRun run, BuildFetch fetch, GatherRequest request, RouteSettings read, ILogger logger, CancellationToken cancellation) =>
        new(new(fetch, request, read, cancellation), new(fetch, request, read, cancellation), new(fetch, logger), new(run, fetch, request, read, cancellation));
}

/// <summary>
/// The sources' answers for one gather or one staleness check, each asked once by the inputs it reads, a failure kept too: the
/// check's games share them, so a component that failed for one game is not asked again for the next. The run's memories
/// keep successes across gathers; this keeps every answer within one. One caller at a time.
/// </summary>
/// <param name="run">The job's view of the sources.</param>
/// <param name="cancellation">The gather's or the check's token.</param>
internal sealed class SourceAnswers(ComponentRun run, CancellationToken cancellation)
{
    private readonly Dictionary<(string Id, string Input), Task> _answers = [];

    /// <summary>Whether <paramref name="failure"/> is a source that could not answer: no usable release, the network, or an answer that is not release data.</summary>
    public static bool IsUnanswered(Exception failure) => failure is ComponentException or NetException or ReleaseDataException;

    /// <summary>The mirror's build lists, NVIDIA's in front.</summary>
    public Task<BuildCatalog> CatalogAsync() => OnceAsync("mirror", "", () => run.Mirror.GetAsync(cancellation));

    /// <summary>Whether <paramref name="id"/> has a rule <see cref="ComponentAsync"/> resolves it by.</summary>
    public bool HasRule(string id) => run.Sources.Ids.Contains(id);

    public Task<ReShadeInstaller> ReShadeAsync() => OnceAsync(ComponentIds.ReShade, "", () => run.ReShade.ResolveAsync(cancellation));

    public Task<FeederRelease> FeederAsync(FeederChoice choice) =>
        OnceAsync(ComponentIds.Feeder, $"{choice.Pick}:{choice.Tag}", () => run.Feeder.ResolveAsync(choice, cancellation));

    public Task<OptiScalerRelease> OptiScalerAsync(OptiScalerBuild build) =>
        OnceAsync(ComponentIds.OptiScaler, build.Key, () => run.OptiScaler.ResolveAsync(build, cancellation));

    public Task<ComponentRelease> LumeniteAsync() => OnceAsync(ComponentIds.Lumenite, "", () => run.Sources.ResolveLumeniteAsync(cancellation));

    /// <summary>Component <paramref name="id"/> as its source's rule resolves it.</summary>
    public Task<ComponentRelease> ComponentAsync(string id) => OnceAsync(id, "", () => run.Sources.ResolveAsync(id, cancellation));

    private Task<T> OnceAsync<T>(string id, string input, Func<Task<T>> ask)
    {
        if (!_answers.TryGetValue((id, input), out Task? answer))
        {
            answer = ask();
            _answers[(id, input)] = answer;
        }

        return (Task<T>)answer;
    }
}
