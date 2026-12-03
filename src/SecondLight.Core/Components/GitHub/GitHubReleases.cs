using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Net;

namespace SecondLight.Core.Components.GitHub;

/// <summary>
/// A GitHub repository's releases: from the API, kept for 6 hours; from a kept answer of any age when
/// the API fails; and from github.com's own release pages when nothing was kept. A refusal (a host
/// off the list, a downgrade, an answer too large) is never covered by another source.
/// </summary>
public sealed class GitHubReleases
{
    /// <summary>The most releases the API lists in one answer.</summary>
    public const int MaxListCount = 100;

    private readonly ReleaseResolver _resolver;

    // Several components pick from the same list (the feeder's choices, wilsjo2's two builds): it is read once per run.
    private readonly ResolutionMemory<(GitHubRepository Repository, int Count), ReleaseListAnswer> _lists;


    /// <summary>Built by a <see cref="ComponentRun"/>; <paramref name="run"/> is its token, which the shared resolutions run under.</summary>
    internal GitHubReleases(NetClient client, TimeProvider time, ILogger<GitHubReleases> logger, CancellationToken run)
    {
        Pages = new(client, logger, run);
        _resolver = new(client, time, logger);
        _lists = new(run);
    }

    /// <summary>github.com's own release pages, shared by every caller of the run.</summary>
    internal ReleasePages Pages { get; }

    /// <summary>The newest release that is neither a draft nor a pre-release, as GitHub names it; <see langword="null"/> when the repository has none.</summary>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    internal Task<ReleaseAnswer?> GetLatestAsync(GitHubRepository repository, CancellationToken cancellationToken) =>
        GetOneAsync(repository.Api("/latest"), token => Pages.LatestAsync(repository, token), cancellationToken);

    /// <summary>The release tagged <paramref name="tag"/>; <see langword="null"/> when the API says there is none.</summary>
    /// <exception cref="ArgumentException">The tag is empty.</exception>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    internal async Task<ReleaseAnswer?> GetByTagAsync(GitHubRepository repository, string tag, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        return await GetOneAsync(repository.Api("/tags/" + Uri.EscapeDataString(tag)), token => Pages.ReleaseAsync(repository, tag, token), cancellationToken);
    }

    /// <summary>
    /// Up to <paramref name="count"/> releases, newest first. From the pages, at most 12, with no
    /// flags or dates known.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not 1 to <see cref="MaxListCount"/>.</exception>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer, or the API does not know the repository.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    internal Task<ReleaseListAnswer> GetListAsync(GitHubRepository repository, int count, CancellationToken cancellationToken) =>
        GetListAsync(repository, count, (pages, repo, token) => pages.ListAsync(repo, count, token), cancellationToken);

    /// <summary>
    /// <see cref="GetListAsync(GitHubRepository, int, CancellationToken)"/>, read once per run: the same answer
    /// for the rest of the run once read, for the callers that pick from one list several times.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not 1 to <see cref="MaxListCount"/>.</exception>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer, or the API does not know the repository.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    internal Task<ReleaseListAnswer> GetListOnceAsync(GitHubRepository repository, int count, CancellationToken cancellationToken) =>
        _lists.GetAsync((repository, count), token => GetListAsync(repository, count, token), cancellationToken);

    /// <summary>
    /// Up to <paramref name="count"/> releases, newest first, with the caller's own reading of
    /// github.com's pages when the API fails and nothing was kept.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not 1 to <see cref="MaxListCount"/>.</exception>
    /// <exception cref="NetException">Neither the API, nor a kept answer, nor the pages could answer, or the API does not know the repository.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    internal async Task<ReleaseListAnswer> GetListAsync(
        GitHubRepository repository,
        int count,
        Func<ReleasePages, GitHubRepository, CancellationToken, Task<IReadOnlyList<GitHubRelease>?>> pagesFallback,
        CancellationToken cancellationToken)
    {
        Uri api = ListApi(repository, count);
        (IReadOnlyList<GitHubRelease>? releases, ReleaseSource source) = await _resolver.ResolveAsync(
            api,
            ReleaseJson.List,
            token => pagesFallback(Pages, repository, token),
            cancellationToken);
        return releases is not null ? new(releases, source) : throw ReleaseResolver.StatusFailure(api, HttpStatusCode.NotFound);
    }

    private static Uri ListApi(GitHubRepository repo, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxListCount);
        return repo.Api("?per_page=" + count.ToString(CultureInfo.InvariantCulture));
    }

    private async Task<ReleaseAnswer?> GetOneAsync(Uri api, Func<CancellationToken, Task<GitHubRelease?>> fromPages, CancellationToken cancellationToken)
    {
        (GitHubRelease? release, ReleaseSource source) = await _resolver.ResolveAsync(api, ReleaseJson.One, fromPages, cancellationToken);
        return release is not null ? new(release, source) : null;
    }
}
