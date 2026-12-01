using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Components.Sources;

/// <summary>
/// DLSS5-Feeder builds, resolved once per choice per run from the 15 newest releases. The
/// author publishes test builds with GitHub's pre-release flag off, so a test build is also told
/// by its tag's own words, and "newest release" never lands on one while a release exists.
/// </summary>
public sealed partial class FeederSource
{
    /// <summary>How many of the newest releases are read, and the only ones an exact tag is looked for in.</summary>
    public const int ListedReleases = 15;

    private static readonly GitHubRepository _repository = ComponentCatalog.Of(ComponentIds.Feeder).Repository;

    private readonly ResolutionMemory<FeederChoice, FeederRelease> _memory;
    private readonly FeederPages _pages;

    private readonly GitHubReleases _releases;
    private readonly ILogger<FeederSource> _logger;

    /// <summary>Built by a <see cref="ComponentRun"/>; <paramref name="run"/> is its token, which the shared resolutions run under.</summary>
    internal FeederSource(GitHubReleases releases, ILogger<FeederSource> logger, CancellationToken run)
    {
        _memory = new(run);
        _pages = new(releases, logger);
        _releases = releases;
        _logger = logger;
    }

    /// <summary>The release <paramref name="choice"/> names; the same answer for the rest of the run once found.</summary>
    /// <exception cref="ComponentException">The tag is not among the 15 newest, there is no release, or the release carries no feeder files.</exception>
    /// <exception cref="NetException">Neither GitHub's API, nor a kept answer, nor the pages could answer.</exception>
    /// <exception cref="ReleaseDataException">The API's answer is not release data.</exception>
    public Task<FeederRelease> ResolveAsync(FeederChoice choice, CancellationToken cancellationToken) =>
        _memory.GetAsync(choice, token => ResolveOnceAsync(choice, token), cancellationToken);

    /// <summary>A test build: flagged a pre-release by GitHub, or carrying a test word in its tag.</summary>
    internal static bool IsTestBuild(GitHubRelease release) => release.Prerelease == true || new ComponentVersion(release.Tag).IsTestBuild;

    private async Task<FeederRelease> ResolveOnceAsync(FeederChoice choice, CancellationToken cancellationToken)
    {
        // Each choice picks from the same list: it is read once per run.
        ReleaseListAnswer list = await _releases.GetListOnceAsync(_repository, ListedReleases, cancellationToken);
        GitHubRelease[] published = [.. list.Releases.Where(release => release.Draft != true)];
        (GitHubRelease release, ReleaseSource source, string? notice) = choice.Pick switch
        {
            FeederPick.ExactTag => (Exact(published, choice.Tag!), list.Source, null),
            FeederPick.NewestPrerelease => (Newest(published), list.Source, null),
            _ => await NewestReleaseAsync(published, list.Source, cancellationToken),
        };
        var resolved = FeederRelease.Of(release, source, notice);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            LogResolved(_logger, release.Tag, choice.Pick, resolved.Package?.Name ?? "loose files");
        }

        return resolved;
    }

    private static GitHubRelease Exact(GitHubRelease[] published, string tag) =>
        Array.Find(published, release => release.Tag == tag)
        ?? throw new ComponentException(ComponentFailure.TagNotListed, Texts.Format("FeederTagNotListed", tag, ListedReleases));

    private static GitHubRelease Newest(GitHubRelease[] published) =>
        published.Length > 0 ? published[0] : throw new ComponentException(ComponentFailure.NoRelease, Texts.Text("FeederNoRelease"));

    private async Task<(GitHubRelease Release, ReleaseSource Source, string? Notice)> NewestReleaseAsync(
        GitHubRelease[] published,
        ReleaseSource listSource,
        CancellationToken cancellationToken)
    {
        if (Array.Find(published, release => !IsTestBuild(release)) is { } stable)
        {
            return (stable, listSource, null);
        }

        // Only test builds among the 15: the pages go back further, by tag alone.
        if (await _pages.NewestReleaseAsync(cancellationToken) is { } walked)
        {
            return (walked.Release, walked.Source, null);
        }

        // Every source answered a test build: GitHub's own "latest", else the newest of the list,
        // installed and said so rather than nothing installed.
        ReleaseAnswer? latest = await _releases.GetLatestAsync(_repository, cancellationToken);
        (GitHubRelease release, ReleaseSource source) = latest is not null ? (latest.Release, latest.Source) : (Newest(published), listSource);
        return (release, source, IsTestBuild(release) ? Texts.Format("FeederEveryReleaseTest", release.Tag) : null);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "DLSS5-Feeder {Tag} ({Pick}): {Files}")]
    private static partial void LogResolved(ILogger logger, string tag, FeederPick pick, string files);
}

/// <summary>Which feeder build the person picked under "feeder build".</summary>
public enum FeederPick
{
    /// <summary>The newest release that is not a test build.</summary>
    NewestRelease,

    /// <summary>The newest build of any kind that is not a draft.</summary>
    NewestPrerelease,

    /// <summary>One tag, among the 15 newest releases.</summary>
    ExactTag,
}

/// <summary>A feeder build choice: one of the two "newest" picks, or an exact tag.</summary>
public sealed record FeederChoice
{
    /// <summary>A pick and its tag, as a record reads them back; <see cref="IsWhole"/> says whether they go together.</summary>
    [JsonConstructor]
    internal FeederChoice(FeederPick pick, string? tag)
    {
        Pick = pick;
        Tag = tag;
    }

    /// <summary>The default: the newest release that is not a test build.</summary>
    public static FeederChoice NewestRelease { get; } = new(FeederPick.NewestRelease, null);

    /// <summary>The newest build of any kind that is not a draft.</summary>
    public static FeederChoice NewestPrerelease { get; } = new(FeederPick.NewestPrerelease, null);

    public FeederPick Pick { get; }

    /// <summary>The exact tag; <see langword="null"/> for the "newest" picks.</summary>
    public string? Tag { get; }

    /// <summary>Whether the tag goes with the pick: an exact tag names one, the "newest" picks none.</summary>
    internal bool IsWhole => Pick == FeederPick.ExactTag ? !string.IsNullOrWhiteSpace(Tag) : Tag is null && Enum.IsDefined(Pick);

    /// <summary>One release by its exact tag.</summary>
    /// <exception cref="ArgumentException">The tag is empty.</exception>
    public static FeederChoice Exact(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        return new(FeederPick.ExactTag, tag);
    }
}

/// <summary>
/// A feeder release and the files to take from it: one zip whose name contains "feeder" (from
/// 0.10.0), else the loose files the release carries.
/// </summary>
/// <param name="Tag">The release's tag.</param>
/// <param name="Package">The zip holding every file; <see langword="null"/> for a release of loose files.</param>
/// <param name="LooseFiles">The feeder files published loose; none when <paramref name="Package"/> is set.</param>
/// <param name="Source">Where the release data came from.</param>
/// <param name="Notice">"Every recent release is a test build", when the default pick had to install one.</param>
public sealed record FeederRelease(string Tag, GitHubAsset? Package, IReadOnlyList<GitHubAsset> LooseFiles, ReleaseSource Source, string? Notice)
{
    /// <summary>The feeder's 64-bit add-on.</summary>
    internal const string Addon64 = "dlss5-feed.addon64";

    /// <summary>The feeder's 32-bit add-on.</summary>
    internal const string Addon32 = "dlss5-feed.addon32";

    /// <summary>The feeder's helper add-on.</summary>
    internal const string HelperAddon = "dlss5-feed-helper.addon64";

    /// <summary>The feeder's 64-bit host process, which runs NGX for a 32-bit game or in helper mode.</summary>
    internal const string Host = HostStem + "64.exe";

    /// <summary>The host's name without its architecture and extension: what marks an executable as the feeder's helper.</summary>
    internal const string HostStem = "dlss5-feed-host";

    /// <summary>The feeder's shader.</summary>
    internal const string Shader = "DLSS5_Feed.fx";

    /// <summary>The files a feeder release publishes loose, before 0.10.0 put them in one zip.</summary>
    public static IReadOnlyList<string> LooseNames { get; } =
        [Addon64, Addon32, HelperAddon, Host, Shader];

    public ComponentVersion Version => new(Tag);

    /// <summary>Whether this is a test build by its tag's own words (the flag is not kept here).</summary>
    public bool IsTestBuild => Version.IsTestBuild;

    /// <summary>
    /// How a file of this release proves itself: the SHA-256 GitHub's API gives for it, else
    /// nothing beyond the magic bytes (the release pages show no digest, and the feeder publishes no sums).
    /// </summary>
    public static Verification VerificationOf(GitHubAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return ComponentCatalog.Of(ComponentIds.Feeder).DigestOr(asset);
    }

    /// <summary>
    /// The release as a component holding <paramref name="files"/>: its zip, else those of its loose files; each checked by
    /// the digest GitHub gives for it.
    /// </summary>
    /// <exception cref="ComponentException">The release publishes loose files and one of <paramref name="files"/> is not among them.</exception>
    internal ComponentRelease Holding(IReadOnlyList<string> files)
    {
        CatalogEntry entry = ComponentCatalog.Of(ComponentIds.Feeder);
        GitHubAsset[] assets = Package is { } package ? [package] : ReleaseAssets.Named(ComponentIds.Feeder, Tag, LooseFiles, files);
        return new(entry, Version, [.. assets.Select(asset => new ComponentDownload(asset.Name, asset.Url, VerificationOf(asset)))], [.. files.Select(file => new ExpectedFile(file))], Source);
    }

    /// <exception cref="ComponentException">The release carries no feeder files.</exception>
    internal static FeederRelease Of(GitHubRelease release, ReleaseSource source, string? notice)
    {
        GitHubAsset? package = release.Assets.FirstOrDefault(asset =>
            asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && asset.Name.Contains("feeder", StringComparison.OrdinalIgnoreCase));
        GitHubAsset[] loose = package is null
            ? [.. release.Assets.Where(asset => LooseNames.Contains(asset.Name, StringComparer.OrdinalIgnoreCase))]
            : [];
        return package is not null || loose.Length > 0
            ? new(release.Tag, package, loose, source, notice)
            : throw new ComponentException(ComponentFailure.NoFiles, Texts.Format("FeederNoFiles", release.Tag));
    }
}
