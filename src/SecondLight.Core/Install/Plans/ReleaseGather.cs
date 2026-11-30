using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The components a gather takes as their sources resolve them: ReShade's setup, the feeder's build, LumeniteFX, and any id
/// <see cref="ComponentSources.ResolveAsync"/> knows.
/// </summary>
/// <param name="run">The job's view of the sources.</param>
/// <param name="fetch">Fetches and records each file.</param>
/// <param name="request">The route, the game and the card.</param>
/// <param name="read">The settings as the route reads them.</param>
/// <param name="cancellation">The gather's token.</param>
internal sealed class ReleaseGather(ComponentRun run, BuildFetch fetch, GatherRequest request, RouteSettings read, CancellationToken cancellation)
{
    /// <summary>Component <paramref name="id"/> as its source resolves it: every file it holds, its archives' files for a pattern, its version and where it came from.</summary>
    public async Task ComponentAsync(string id) => await AddAsync(await run.Sources.ResolveAsync(id, cancellation), null);

    /// <summary>LumeniteFX at its newest commit, with the files of the one provider the feeder reads from it.</summary>
    public async Task LumeniteAsync() => await AddAsync(await run.Sources.ResolveLumeniteAsync(cancellation), null);

    /// <summary>
    /// The feeder build the person chose, holding the files the game needs; "every recent release is a test build" said when the
    /// default pick had to install one.
    /// </summary>
    public async Task FeederAsync()
    {
        FeederRelease release = await run.Feeder.ResolveAsync(read.Feeder, cancellation);
        await AddAsync(release.Holding(FeederRoute.Files(request.Facts, read)), release.Notice);
    }

    /// <summary>
    /// The tag of the feeder build the route installs, which the <c>renodx-dlss5</c> pins read (resolved once per run); null when
    /// it installs none.
    /// </summary>
    public async Task<string?> FeederTagAsync() =>
        RouteComponents.For(request.Route, request.Facts, request.Settings).Contains(ComponentIds.Feeder)
            ? (await run.Feeder.ResolveAsync(read.Feeder, cancellation)).Tag
            : null;

    // The release's files fetched and recorded under the names the plan asks for, with its members, its version and notices.
    private async Task AddAsync(ComponentRelease release, string? notice)
    {
        string id = release.Id;
        FetchedComponent fetched = await fetch.FetchAsync(release);
        foreach (ExpectedFile file in release.Files)
        {
            // An optional file the release lacks is not there.
            if (fetched.Files.TryGetValue(file.Path, out string? path))
            {
                await fetch.AddAsync(id, file.Name, path);
            }
        }

        fetch.Gathered.AddMembers(id, fetched.Held);
        fetch.Gathered.Version(id, release.Version.Label);
        fetch.Gathered.Note(release.Notice);
        fetch.Gathered.Note(notice);
    }

    /// <summary>
    /// Component <paramref name="id"/> as <see cref="ComponentAsync"/> takes it, for an extra the install carries on without: a
    /// release that changed shape, a refusal or a download that failed is kept as its failure, which the plan says as a warning.
    /// </summary>
    public async Task OptionalAsync(string id)
    {
        try
        {
            await ComponentAsync(id);
        }
        catch (Exception failure) when (failure is ComponentException or NetException or Archives.ArchiveException)
        {
            fetch.Gathered.Fail(id, failure.Message);
        }
    }

    /// <summary>The pinned Remix runtime as <see cref="OptionalAsync"/> takes it, and which fork it is, read from its download.</summary>
    public async Task RemixRuntimeAsync()
    {
        await OptionalAsync(ComponentIds.RemixRuntime);
        if (fetch.Gathered.Failure(ComponentIds.RemixRuntime) is null && fetch.Gathered.Of(ComponentIds.RemixRuntime, KnownFiles.D3d9).Source is CachedSource cached)
        {
            fetch.Gathered.SwappedFlavour = await RemixNeuralPass.FlavourAsync(cached.Path, cancellation);
        }
    }

    /// <summary>The setup's runtimes and layer manifests, the manifests' bytes kept for the layer step.</summary>
    public async Task ReShadeAsync()
    {
        ReShadeInstaller installer = await run.ReShade.ResolveAsync(cancellation);
        FetchedComponent fetched = await fetch.FetchAsync(installer.Release);
        foreach (string file in ReShadeInstaller.Files)
        {
            await (file is ReShadeInstaller.Manifest64 or ReShadeInstaller.Manifest32
                ? fetch.AddContentAsync(ComponentIds.ReShade, file, fetched.Files[file])
                : fetch.AddAsync(ComponentIds.ReShade, file, fetched.Files[file]));
        }

        fetch.Gathered.AddMembers(ComponentIds.ReShade, fetched.Held);
        fetch.Gathered.Version(ComponentIds.ReShade, installer.Version.Label);
    }
}
