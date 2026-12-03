using SecondLight.Core.Components;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// A runtime's version: the four numbers of its fixed file info, shown without a zero fourth part (<c>310.8.0.0</c> reads
/// <c>310.8.0</c>); the empty version when none is readable. Versions compare as numbers part by part, through
/// <see cref="ComponentVersion"/>'s order.
/// </summary>
internal static class RuntimeVersions
{
    /// <summary>
    /// Whether a file of <paramref name="version"/> is behind <paramref name="newest"/>, the version stamped in NVIDIA's
    /// published file of its family: only when both are known and the file's is lower. Equal or higher is current, so a game
    /// shipping a newer preview is never downgraded; the empty version is never behind.
    /// </summary>
    public static bool IsBehind(string version, string? newest) =>
        !string.IsNullOrEmpty(version) && !string.IsNullOrEmpty(newest)
        && new ComponentVersion(version).CompareTo(new ComponentVersion(newest)) == VersionOrder.Older;
}
