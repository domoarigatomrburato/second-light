namespace SecondLight.Core.Storage;

/// <summary>
/// A rename or a delete of a file another program holds for a moment, as antivirus and indexers do, tried
/// again a few times before its failure counts: the one retry every such change goes through.
/// </summary>
internal static class HeldFileRetry
{
    /// <summary>How many times a change is tried in all.</summary>
    private const int Tries = 6;

    /// <summary>The waits between the tries of a rename or delete another program holds: 100 ms, so 6 tries in all.</summary>
    internal static IReadOnlyList<TimeSpan> HeldWaits { get; } = [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(100), Tries - 1)];

    /// <summary>Runs <paramref name="change"/>, tried again after each of <see cref="HeldWaits"/> while another program holds the file.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static Task RetryWhileHeldAsync(Action change, TimeProvider time, CancellationToken cancellationToken) =>
        RetryWhileHeldAsync(change, HeldWaits, time, cancellationToken);

    /// <summary>Deletes the file at <paramref name="path"/>, if any, tried again while another program holds it.</summary>
    /// <exception cref="IOException">The file could not be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is still held, or cannot be deleted.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static Task DeleteAsync(string path, TimeProvider time, CancellationToken cancellationToken) =>
        RetryWhileHeldAsync(() => File.Delete(path), time, cancellationToken);

    /// <summary>
    /// Runs <paramref name="change"/> (a rename, a delete), trying again after each wait of <paramref name="waits"/>
    /// in turn while another program holds the file. The last failure is thrown.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static async Task RetryWhileHeldAsync(Action change, IReadOnlyList<TimeSpan> waits, TimeProvider time, CancellationToken cancellationToken)
    {
        for (int tried = 0; ; tried++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                change();
                return;
            }
            catch (Exception held) when (tried < waits.Count && IsHeld(held))
            {
                await Task.Delay(waits[tried], time, cancellationToken);
            }
        }
    }

    /// <summary>Whether <paramref name="failure"/> is how Windows reports a change to a file another program holds open: either way.</summary>
    internal static bool IsHeld(Exception failure) =>
        failure is UnauthorizedAccessException || IoErrors.IsSharingViolation(failure);
}
