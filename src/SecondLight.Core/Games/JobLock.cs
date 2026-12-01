using System.Text;
using SecondLight.Core.Platform;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Games;

/// <summary>A job found the job lock held, and waits for it.</summary>
/// <param name="Holder">What the holder says it is doing (<c>install on Half-Life 2</c>); null when its note cannot be read.</param>
public sealed record JobWaiting(string? Holder);

/// <summary>
/// The job lock (platform.md, "Jobs" and "Single instance"): one named mutex for the user's session, the same in every
/// process of the tool, held by every writing job for its whole run, so one job writes at a time, across the app and the command
/// line and within one process. The holder writes what it is doing to a note beside the tool's data; a job that finds the lock
/// held is told the note once, then waits. A holder that died leaves the mutex abandoned, which counts as free: the record's
/// journal lets the next write finish the folder.
/// </summary>
/// <remarks>
/// A mutex belongs to the thread that took it, and a job awaits across threads, so each hold runs on a thread of its own
/// that takes the mutex, waits for the job to end, then releases it.
/// </remarks>
/// <param name="name">The mutex's name, the same in every process.</param>
/// <param name="notePath">The holder's note.</param>
/// <param name="open">Opens the mutex: <see cref="NamedMutex.Open"/>, or the tests' refusal.</param>
internal sealed class JobLock(string name, string notePath, Func<string, Mutex> open)
{
    /// <summary>The mutex every process of the tool holds around a job.</summary>
    public const string Name = @"Local\second-light-job";

    /// <summary>The note's file name, in the tool's data folder.</summary>
    public const string NoteName = "job.txt";

    // The hold's thread only waits: a small stack is enough.
    private const int StackBytes = 256 * 1024;

    // How long disposing a hold waits for its thread to delete the note and release the mutex, which take no time.
    private static readonly TimeSpan _releaseWait = TimeSpan.FromSeconds(10);

    // A note is one short line; anything longer was not written by the tool.
    private const int MaxNoteBytes = 4096;

    /// <summary>
    /// Holds the lock for a job doing <paramref name="doing"/>, waiting while another job holds it; <paramref name="waiting"/> is
    /// told once, as the wait starts, what the holder is doing. Disposing the answer releases it.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting.</exception>
    /// <exception cref="JobLockRefusedException">The mutex exists with an access list that refuses this process.</exception>
    /// <remarks>Whatever <paramref name="waiting"/> throws fails the take, the lock left as it was.</remarks>
    public async Task<IDisposable> TakeAsync(string doing, IProgress<JobWaiting>? waiting, CancellationToken cancellationToken)
    {
        Hold hold = new();
        hold.Start(new(() => Run(hold, doing, waiting, cancellationToken), StackBytes) { IsBackground = true, Name = "second-light job lock" });
        await hold.Taken.Task;
        return hold;
    }

    // What the holder's note says; null when there is none or it cannot be read.
    private string? Note() => BoundedFile.Read(notePath, MaxNoteBytes).Bytes is { Length: > 0 } bytes ? Encoding.UTF8.GetString(bytes) : null;

    // On the hold's own thread, whose exceptions would end the process: whatever is thrown goes to the job instead, and the
    // mutex, when taken, is released on the way out.
    private void Run(Hold hold, string doing, IProgress<JobWaiting>? waiting, CancellationToken cancellationToken)
    {
        try
        {
            Holding(hold, doing, waiting, cancellationToken);
        }
        catch (Exception failed) when (hold.Fail(failed))
        {
            // Told to the job.
        }
    }

    // Takes the mutex, says what the job does, and keeps both until the job ends.
    private void Holding(Hold hold, string doing, IProgress<JobWaiting>? waiting, CancellationToken cancellationToken)
    {
        using NamedMutex? held = Take(hold, waiting, cancellationToken);
        if (held is null)
        {
            return;
        }

        WriteNote(doing);
        _ = hold.Taken.TrySetResult();
        hold.Ended.Task.GetAwaiter().GetResult();
        DeleteNote();
    }

    // At once when free; else the holder's note told, then the wait. Null, with hold told why, when it could not be taken.
    private NamedMutex? Take(Hold hold, IProgress<JobWaiting>? waiting, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return NamedMutex.TryHold(name, open) ?? Wait(waiting, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _ = hold.Taken.TrySetCanceled(cancellationToken);
        }
        catch (Exception refused) when (NamedMutex.IsRefusal(refused))
        {
            _ = hold.Taken.TrySetException(new JobLockRefusedException(refused));
        }

        return null;
    }

    // The holder's note told, then the wait.
    private NamedMutex Wait(IProgress<JobWaiting>? waiting, CancellationToken cancellationToken)
    {
        waiting?.Report(new(Note()));
        return NamedMutex.Hold(name, open, cancellationToken);
    }

    // The note is a courtesy to whoever waits: one that cannot be written leaves them told nothing.
    private void WriteNote(string doing)
    {
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(notePath)!);
            File.WriteAllText(notePath, doing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing to say then.
        }
    }

    private void DeleteNote()
    {
        try
        {
            File.Delete(notePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next holder writes over it.
        }
    }

    /// <summary>
    /// One job's hold: taken once its thread holds the mutex; disposing it ends the job and returns once the thread has
    /// deleted the note and released the mutex, so a job started next finds the lock free.
    /// </summary>
    private sealed class Hold : IDisposable
    {
        private Thread? _thread;

        public TaskCompletionSource Taken { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Start(Thread thread)
        {
            _thread = thread;
            thread.Start();
        }

        /// <summary>Hands <paramref name="failed"/> to the job, when it still waits for the take; always true, so the thread ends quietly.</summary>
        public bool Fail(Exception failed)
        {
            _ = Taken.TrySetException(failed);
            return true;
        }

        public void Dispose()
        {
            _ = Ended.TrySetResult();
            _ = _thread?.Join(_releaseWait);
        }
    }
}
