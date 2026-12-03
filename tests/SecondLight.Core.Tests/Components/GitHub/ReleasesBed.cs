using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging.Testing;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;
using SecondLight.Core.Tests.Net;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Components.GitHub;

/// <summary><see cref="GitHubReleases"/> on the network test bed, one attempt per request, answering from <see cref="ReleaseFixtures"/>.</summary>
internal sealed class ReleasesBed : IDisposable
{
    public const string Repo = "doitsujin/dxvk";
    public static readonly GitHubRepository Repository = GitHubRepository.Parse(Repo);
    public static readonly string ApiLatest = ComponentsBed.Api(Repo, "/latest");
    public static readonly string ApiTag = ComponentsBed.Api(Repo, "/tags/v3.2");
    public static readonly string LatestPage = ComponentsBed.LatestPage(Repo);

    private readonly CancellationToken _cancellation;
    private readonly Runs _runs;

    public ReleasesBed(TestContext context, NetOptions? options = null)
    {
        _cancellation = context.CancellationToken;
        Net = new(context, options ?? TestBed.SingleAttempt);
        _runs = new(Net);
        Releases = _runs.Next(_cancellation).Releases;
    }

    public TestBed Net { get; }

    public FakeServer Server => Net.Server;

    public FakeLogger Log => _runs.Loggers.Of<GitHubReleases>();

    public GitHubReleases Releases { get; }

    public static string ApiList(int count) => ComponentsBed.ApiList(Repo, count);

    public static string ListPage(int page) => ComponentsBed.ListPage(Repo, page);

    public static string Expanded(string tag) => ComponentsBed.Expanded(Repo, tag);

    /// <summary>The API answers a primary rate limit: 403 with no requests left until an hour from now.</summary>
    public ReleasesBed RateLimited(string url)
    {
        string reset = Net.Time.GetUtcNow().AddHours(1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        Server.Answer(
            url,
            HttpStatusCode.Forbidden,
            ReleaseFixtures.Fixture("rate-limited-403.json"),
            ("x-ratelimit-limit", "60"),
            ("x-ratelimit-remaining", "0"),
            ("x-ratelimit-used", "60"),
            ("x-ratelimit-reset", reset),
            ("x-ratelimit-resource", "core"));
        return this;
    }

    /// <summary>The API answers a secondary rate limit: 429 with a <c>Retry-After</c>.</summary>
    public ReleasesBed SecondaryRateLimited(string url)
    {
        Server.Answer(url, HttpStatusCode.TooManyRequests, ReleaseFixtures.Fixture("rate-limited-429.json"), ("Retry-After", "60"));
        return this;
    }

    public ReleasesBed Unreachable(string url)
    {
        _ = Server.Unreachable(url);
        return this;
    }

    /// <summary>The captured list page as page 1, and an asset fragment for each of its tags.</summary>
    public ReleasesBed Pages()
    {
        Server.Answer(ListPage(1), HttpStatusCode.OK, ReleaseFixtures.Fixture("dxvk-releases-page.html"));
        return Fragments(ReleaseFixtures.PageTags);
    }

    public ReleasesBed Fragments(params IEnumerable<string> tags)
    {
        foreach (string tag in tags)
        {
            Server.Answer(Expanded(tag), HttpStatusCode.OK, ReleaseFixtures.ExpandedFor(tag));
        }

        return this;
    }

    public Task<ReleaseListAnswer> List(int count) => List(Releases, count, _cancellation);

    /// <summary>Up to <paramref name="count"/> of this bed's repository's releases, as <paramref name="releases"/> reads them.</summary>
    public static Task<ReleaseListAnswer> List(GitHubReleases releases, int count, CancellationToken cancellationToken) =>
        releases.GetListAsync(Repository, count, cancellationToken);

    public Task<ReleaseAnswer?> Latest() => Releases.GetLatestAsync(Repository, _cancellation);

    public Task<ReleaseAnswer?> ByTag(string tag) => Releases.GetByTagAsync(Repository, tag, _cancellation);

    public int RequestsTo(string url) => Server.RequestsTo(url);

    public int RequestsToApi => Server.Requests.Count(request => request.Url.Host == "api.github.com");

    public void Dispose() => Net.Dispose();
}
