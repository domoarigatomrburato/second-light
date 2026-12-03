using SecondLight.Core.Archives;
using SecondLight.Core.Components.GitHub;
using SecondLight.Core.Net;

namespace SecondLight.Core.Components;

/// <summary>How a gather or a staleness check tells a source's failure from one on the tool's own side.</summary>
internal static class ComponentFailures
{
    /// <summary>
    /// Whether <paramref name="failure"/> is a source that could not deliver: no usable release, the network, an answer that is
    /// not release data, or an archive refused. A disk failure on the tool's own side is none of these.
    /// </summary>
    public static bool IsSourceFailure(Exception failure) =>
        failure is ComponentException or NetException or ReleaseDataException or ArchiveException;

    /// <summary>Whether a fetch into the download cache failed: the source, or the disk on the tool's own side.</summary>
    public static bool IsFetchFailure(Exception failure) =>
        IsSourceFailure(failure) || failure is IOException or UnauthorizedAccessException;
}
