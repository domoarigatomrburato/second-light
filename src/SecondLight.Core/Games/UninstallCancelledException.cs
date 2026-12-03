namespace SecondLight.Core.Games;

/// <summary>
/// An uninstall was cancelled: what its record still lists is said, read once the job stopped. An
/// <see cref="OperationCanceledException"/> still; the cancellation the job threw is inside, an
/// <see cref="Install.InstallCancelledException"/> when a layer's taking back rolled back.
/// </summary>
public sealed class UninstallCancelledException : OperationCanceledException
{
    internal UninstallCancelledException(IReadOnlyList<string> left, OperationCanceledException cancelled)
        : base(cancelled.Message, cancelled, cancelled.CancellationToken) => Left = left;

    /// <summary>The paths the folder's record still lists, as recorded; empty when there is no record left.</summary>
    public IReadOnlyList<string> Left { get; }
}
