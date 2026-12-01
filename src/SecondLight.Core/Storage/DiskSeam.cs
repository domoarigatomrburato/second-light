using Microsoft.Win32.SafeHandles;

namespace SecondLight.Core.Storage;

/// <summary>
/// The rename, the delete and the flush the install disk's writes go through (the transaction's changes and the record's
/// saves): the seam a test holds a file with, or leaves out the durability a simulated crash does not need. Production code
/// takes <see cref="Real"/>.
/// </summary>
/// <param name="Move">Renames a file to a name that must be free.</param>
/// <param name="Delete">Deletes a file.</param>
/// <param name="Replace">Renames a file over another, replacing it in one step.</param>
/// <param name="Flush">Puts a written file's bytes on the disk, so a crash or a power cut after it keeps them.</param>
internal sealed record DiskSeam(Action<string, string> Move, Action<string> Delete, Action<string, string> Replace, Action<SafeFileHandle> Flush)
{
    /// <summary>The file system's own: a move never replaces a file; a replace does; a flush waits for the disk.</summary>
    public static DiskSeam Real { get; } = new(
        static (from, to) => File.Move(from, to, overwrite: false),
        File.Delete,
        static (from, to) => File.Move(from, to, overwrite: true),
        RandomAccess.FlushToDisk);

    /// <summary>
    /// <see cref="AtomicFile.WriteAsync(string, Func{Stream, CancellationToken, Task}, Func{string, CancellationToken, Task}?, TimeProvider, CancellationToken)"/>
    /// on this disk: the temporary file put on it through <see cref="Flush"/>, then taking the target's name through
    /// <paramref name="move"/> (<see cref="Move"/> or <see cref="Replace"/>).
    /// </summary>
    /// <exception cref="IOException">The write or the move failed.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder or the target cannot be written.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public Task WriteAsync(string path, Func<Stream, CancellationToken, Task> write, Func<string, CancellationToken, Task>? check, TimeProvider time, Action<string, string> move, CancellationToken cancellationToken) =>
        AtomicFile.WriteAsync(path, write, check, time, move, Flush, cancellationToken);
}
