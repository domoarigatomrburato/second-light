using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;

namespace SecondLight.Core.Components.Mirror;

/// <summary>
/// The builds of <c>RankFTW/rhi-repo</c>, the mirror that carries the <c>nvngx_dlssnr.dll</c> and RenoDX
/// builds, grouped into families, with NVIDIA's own runtimes put in front. The mirror's list comes
/// from the API's release list (one page of 100, with each pinned build it no longer reaches asked
/// for by its tag), else github.com's pages, shortened to three builds per family, always keeping
/// the builds the tool pins. The list is remembered for the run, except the shortened one and
/// one that lacks a pin the network kept from it: the next install asks the API again.
/// </summary>
public sealed class MirrorCatalog
{
    private static readonly GitHubRepository _repository = GitHubRepository.Parse(ComponentRepositories.Mirror);

    private readonly MirrorPins _pins;
    private readonly ResolutionMemory<bool, MirrorList> _memory;

    private readonly GitHubReleases _releases;
    private readonly NvidiaRuntimes _nvidia;

    /// <summary>Built by a <see cref="ComponentRun"/>; <paramref name="run"/> is its token, which the shared resolutions run under.</summary>
    internal MirrorCatalog(GitHubReleases releases, NvidiaRuntimes nvidia, ILogger<MirrorCatalog> logger, CancellationToken run)
    {
        _pins = new(releases, _repository, logger);
        _memory = new(run, list => list.Complete);
        _releases = releases;
        _nvidia = nvidia;
    }

    /// <summary>
    /// Every family's builds, newest first, NVIDIA's runtimes in front of the mirror's; with NVIDIA's
    /// list unread, the mirror's alone, and the catalog says so.
    /// </summary>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer, or the API does not know the repository.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    public async Task<BuildCatalog> GetAsync(CancellationToken cancellationToken)
    {
        // NVIDIA's HEAD goes out while the mirror's list is read; a failure of the mirror's is the one thrown.
        Task<IReadOnlyList<BuildEntry>> nvidia = _nvidia.GetAsync(cancellationToken);
        Task<MirrorList> reading = _memory.GetAsync(true, ReadAsync, cancellationToken);
        await Task.WhenAll(reading, nvidia);
        MirrorList mirror = await reading;
        IReadOnlyList<BuildEntry> runtimes = await nvidia;
        Dictionary<BuildFamily, IReadOnlyList<BuildEntry>> families = [with(mirror.Families)];
        foreach (IGrouping<BuildFamily, BuildEntry> own in runtimes.GroupBy(entry => entry.Family))
        {
            families[own.Key] = [.. own, .. families.GetValueOrDefault(own.Key) ?? []];
        }

        return new(families, mirror.Source, nvidiaListUnread: runtimes.Count == 0);
    }

    private async Task<MirrorList> ReadAsync(CancellationToken cancellationToken)
    {
        ReleaseListAnswer list = await ReadListAsync(cancellationToken);
        if (list.Source.Origin == ReleaseOrigin.Pages)
        {
            return new(MirrorReleases.Group(list.Releases), list.Source, Complete: false);
        }

        (IReadOnlyList<GitHubRelease> all, bool complete) = await _pins.AddMissingAsync(list.Releases, cancellationToken);
        return new(MirrorReleases.Group(all), list.Source, complete);
    }

    // One page of 100 from the API, else the pages walked as far as needed.
    private Task<ReleaseListAnswer> ReadListAsync(CancellationToken cancellationToken) =>
        _releases.GetListAsync(
            _repository,
            GitHubReleases.MaxListCount,
            (pages, repo, token) => new MirrorPages(pages, repo).ReadAsync(token),
            cancellationToken);

    // Complete: read from the API with every pin the network could be asked for, so kept for the run.
    private sealed record MirrorList(Dictionary<BuildFamily, IReadOnlyList<BuildEntry>> Families, ReleaseSource Source, bool Complete);
}
