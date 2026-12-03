using SecondLight.Core.Install;

namespace SecondLight.Core.Games;

/// <summary>
/// An uninstall was cancelled: what its record still lists, read once the job stopped, and how a taking back that rolled back
/// ended. An <see cref="OperationCanceledException"/> still, so a caller that only stops on a cancellation needs nothing more.
/// </summary>
public sealed class UninstallCancelledException : OperationCanceledException
{
    internal UninstallCancelledException(IReadOnlyList<string> left, InstallFailed? failed, OperationCanceledException cancelled)
        : base(cancelled.Message, cancelled, cancelled.CancellationToken)
    {
        Left = left;
        Failed = failed;
    }

    /// <summary>The paths the folder's record still lists, as recorded; empty when there is no record left.</summary>
    public IReadOnlyList<string> Left { get; }

    /// <summary>
    /// How the uninstall ended when the DLSS 5 install's layer was being taken back in a transaction, which rolled back: the note
    /// kept for the folder; null when it stopped between two paths of the record, or while waiting for the job lock.
    /// </summary>
    public InstallFailed? Failed { get; }
}
