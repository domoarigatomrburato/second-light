using SecondLight.Core.Components;
using SecondLight.Core.Executables;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// A runtime's version: the four numbers of its fixed file info, shown without a zero fourth part (<c>310.8.0.0</c> reads
/// <c>310.8.0</c>); the empty version when none is readable. Versions compare as numbers part by part, through
/// <see cref="ComponentVersion"/>'s order.
/// </summary>
public static class RuntimeVersions
{
    /// <summary>
    /// Whether a file of <paramref name="version"/> is behind <paramref name="newest"/>, the version stamped in NVIDIA's
    /// published file of its family: only when both are known and the file's is lower. Equal or higher is current, so a game
    /// shipping a newer preview is never downgraded; the empty version is never behind.
    /// </summary>
    public static bool IsBehind(string version, string? newest) =>
        !string.IsNullOrEmpty(version) && !string.IsNullOrEmpty(newest)
        && new ComponentVersion(version).CompareTo(new ComponentVersion(newest)) == VersionOrder.Older;

    /// <summary>
    /// The version of the x64 image at <paramref name="path"/>; the empty version when it has none or cannot be read (it is
    /// listed, never offered an update); <see langword="null"/> when the file reads as another kind of image, or is gone.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task<string?> ReadX64Async(string path, CancellationToken cancellationToken)
    {
        try
        {
            using PeImage image = await PeImage.OpenAsync(path, cancellationToken);
            return image.Bitness == Bitness.Bits64 ? await VersionResource.ReadAsync(image, cancellationToken) : null;
        }
        catch (PeException e) when (e.Reason != PeFailure.Unreadable)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return File.Exists(path) ? "" : null;
        }
    }
}
