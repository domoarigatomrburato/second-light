using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Graphics;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install.Plans;

/// <summary>What the optiscaler route gathers its own way: the chosen build's package, and the person's own frame generation files.</summary>
/// <param name="run">The job's view of the sources.</param>
/// <param name="fetch">Fetches and records each file.</param>
/// <param name="request">The gather's request, which names where the tool keeps the person's own files.</param>
/// <param name="read">The settings as the route reads them.</param>
/// <param name="cancellation">The gather's token.</param>
internal sealed class OptiScalerGather(ComponentRun run, BuildFetch fetch, GatherRequest request, RouteSettings read, CancellationToken cancellation)
{
    /// <summary>
    /// The chosen build's package, unpacked in the cache and checked to be one: every file as a member of the package by its
    /// path below the folder holding <c>OptiScaler.dll</c>, and the bytes of its own <c>OptiScaler.ini</c>, which a new file
    /// starts from.
    /// </summary>
    public async Task PackageAsync()
    {
        OptiScalerRelease release = await run.OptiScaler.ResolveAsync(read.OptiScaler, cancellation);
        OptiScalerPackage package = await run.OptiScaler.FetchAsync(release, fetch.Progress, cancellation);
        await MembersAsync(package.Folder);
        fetch.Gathered.Version(ComponentIds.OptiScaler, release.Version.Label);
        fetch.Gathered.Note(release.Source.Notice);
    }

    // Every file below the package's folder, and its own settings file's bytes.
    private async Task MembersAsync(string folder)
    {
        fetch.Gathered.AddMembers(ComponentIds.OptiScaler, ComponentLayout.Unpacked(folder));
        string ini = Path.Join(folder, KnownFiles.OptiScalerIni);
        if (File.Exists(ini))
        {
            await fetch.AddContentAsync(ComponentIds.OptiScaler, KnownFiles.OptiScalerIni, ini);
        }
    }

    /// <summary>
    /// The person's own frame generation files from the tool's copy (<see cref="GatherRequest.OwnFrameGenerationStore"/>), each
    /// under the name it goes in under, the set's name recorded as its version. Phase 1 refuses a copy that is gone.
    /// </summary>
    /// <exception cref="IOException">The copy went between phase 1 and the gather.</exception>
    public async Task OwnFilesAsync()
    {
        OwnFrameGeneration files = read.OwnFrameGeneration ?? throw new InvalidOperationException("no frame generation files were chosen");
        string store = request.OwnFrameGenerationStore ?? throw new FileNotFoundException("the tool keeps no frame generation files");
        foreach (string name in files.FileNames())
        {
            await fetch.AddAsync(ComponentIds.OwnFrameGeneration, name, files.StoredAt(store, name));
        }

        fetch.Gathered.Version(ComponentIds.OwnFrameGeneration, files.StoreFolder());
    }
}
