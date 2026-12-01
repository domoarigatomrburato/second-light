using Microsoft.Extensions.Logging;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;

namespace SecondLight.Core.Components.Mirror;

/// <summary>
/// The pinned builds the API's release list no longer reaches: the list stops at 100 releases and the
/// pins are old builds, so each one missing from it is asked for by its tag, like any API answer.
/// </summary>
internal sealed partial class MirrorPins(GitHubReleases releases, ILogger logger)
{
    /// <summary>
    /// The list with every pinned build it lacks and the API has. <c>Complete</c> is false when a pin
    /// could not be asked (the network failed), so the list is not remembered and the next install asks again;
    /// a tag the API does not know stays missing, and a pick that needs it refuses.
    /// </summary>
    public async Task<(IReadOnlyList<GitHubRelease> Releases, bool Complete)> AddMissingAsync(IReadOnlyList<GitHubRelease> list, CancellationToken cancellationToken)
    {
        bool complete = true;
        IReadOnlyList<GitHubRelease> all = await AddMissingAsync(list, TagsOf(list), (tag, token) => ByTagAsync(tag, () => complete = false, token), cancellationToken);
        return (all, complete);
    }

    /// <summary>
    /// The list with every pinned build not in <paramref name="seen"/> that <paramref name="byTag"/> finds, asked for one tag
    /// at a time, whichever way the list was read; a pin seen and dropped is not asked again, and a tag <paramref name="byTag"/>
    /// answers with null for stays missing.
    /// </summary>
    public static async Task<IReadOnlyList<GitHubRelease>> AddMissingAsync(
        IReadOnlyList<GitHubRelease> list,
        IReadOnlySet<string> seen,
        Func<string, CancellationToken, Task<GitHubRelease?>> byTag,
        CancellationToken cancellationToken)
    {
        List<GitHubRelease> all = [.. list];
        foreach (string tag in RenodxPins.Tags.Where(tag => !seen.Contains(tag)))
        {
            if (await byTag(tag, cancellationToken) is { } release)
            {
                all.Add(release);
            }
        }

        return all;
    }

    private static HashSet<string> TagsOf(IReadOnlyList<GitHubRelease> list) => list.Select(release => release.Tag).ToHashSet(StringComparer.Ordinal);

    // The pinned build the API has under tag; null when it does not know the tag, or when the network failed, which failed says.
    private async Task<GitHubRelease?> ByTagAsync(string tag, Action failed, CancellationToken cancellationToken)
    {
        ReleaseAnswer? answer = await NetFallback.OrNullAsync(releases.GetByTagAsync(ComponentRepositories.Mirror, tag, cancellationToken), failure =>
        {
            failed();
            if (logger.IsEnabled(LogLevel.Warning))
            {
                LogPinFailed(logger, tag, failure.Host, failure.Kind);
            }
        });
        return answer?.Release;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The pinned build {Tag} could not be asked for at {Host} ({Kind}); the build list goes without it this time")]
    private static partial void LogPinFailed(ILogger logger, string tag, string host, NetErrorKind kind);
}
