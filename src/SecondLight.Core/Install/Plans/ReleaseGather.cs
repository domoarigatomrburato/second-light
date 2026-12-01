using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Net;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// The components a gather takes as their sources resolved them (<see cref="ComponentResolution"/>): ReShade's setup, the
/// feeder's build, LumeniteFX, the optional extras, and any id <see cref="ComponentSources.ResolveAsync"/> knows.
/// </summary>
/// <param name="fetch">Fetches and records each file.</param>
/// <param name="request">The route, the game and the card.</param>
/// <param name="read">The settings as the route reads them.</param>
/// <param name="cancellation">The gather's token.</param>
internal sealed class ReleaseGather(BuildFetch fetch, GatherRequest request, RouteSettings read, CancellationToken cancellation)
{
    /// <summary><paramref name="release"/>: every file it holds, its archives' files for a pattern, its version and where it came from.</summary>
    public Task ComponentAsync(ComponentRelease release) => AddAsync(release, null);

    /// <summary>
    /// The feeder build the person chose, holding the files the game needs; "every recent release is a test build" said when the
    /// default pick had to install one.
    /// </summary>
    public Task FeederAsync(FeederRelease release) => AddAsync(release.Holding(FeederRoute.Files(request.Facts, read)), release.Notice);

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
    /// <paramref name="release"/> as <see cref="ComponentAsync"/> takes it, for an extra the install carries on without: a
    /// release that changed shape, a refusal or a download that failed is kept as its failure, which the plan says as a warning.
    /// </summary>
    public async Task OptionalAsync(ComponentRelease release)
    {
        try
        {
            await ComponentAsync(release);
        }
        catch (Exception failure) when (failure is ComponentException or NetException or Archives.ArchiveException)
        {
            fetch.Gathered.Fail(release.Id, failure.Message);
        }
    }

    /// <summary>An extra the install carries on without whose source could not resolve it, kept as its failure.</summary>
    public Task FailAsync(string id, string why)
    {
        fetch.Gathered.Fail(id, why);
        return Task.CompletedTask;
    }

    /// <summary>The pinned Remix runtime as <see cref="OptionalAsync"/> takes it, and which fork it is, read from its download.</summary>
    public async Task RemixRuntimeAsync(ComponentRelease release)
    {
        await OptionalAsync(release);
        if (fetch.Gathered.Failure(ComponentIds.RemixRuntime) is null && fetch.Gathered.Of(ComponentIds.RemixRuntime, KnownFiles.D3d9).Source is CachedSource cached)
        {
            fetch.Gathered.SwappedFlavour = await RemixNeuralPass.FlavourAsync(cached.Path, cancellation);
        }
    }

    /// <summary>The setup's runtimes and layer manifests, the manifests' bytes kept for the layer step.</summary>
    public async Task ReShadeAsync(ReShadeInstaller installer)
    {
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
