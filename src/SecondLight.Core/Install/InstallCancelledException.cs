namespace SecondLight.Core.Install;

/// <summary>
/// The install was cancelled during its transaction: what it had written was taken back out as far as it could be, and the
/// folder's note kept. An <see cref="OperationCanceledException"/> still, so a caller that only stops on a cancellation needs
/// nothing more; one that tells the person how it ended reads <see cref="Failed"/>, as for any install that stops.
/// </summary>
public sealed class InstallCancelledException : OperationCanceledException
{
    internal InstallCancelledException(InstallFailed failed, OperationCanceledException cancelled)
        : base(failed.Note.Text, cancelled, cancelled.CancellationToken) => Failed = failed;

    /// <summary>How the install ended: the note kept for the folder, its opening saying what became of it.</summary>
    public InstallFailed Failed { get; }
}
