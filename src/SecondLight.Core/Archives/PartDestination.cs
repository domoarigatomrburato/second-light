using SecondLight.Core.Storage;

namespace SecondLight.Core.Archives;

/// <summary>
/// A destination written as <c>&lt;destination&gt;.part</c> and moved into place only once every
/// check passed, so a refused or cancelled extraction leaves nothing.
/// </summary>
internal sealed class PartDestination
{
    private readonly string _destination;
    private readonly bool _isDirectory;
    private readonly TimeProvider _time;

    private PartDestination(string destination, bool isDirectory, TimeProvider time)
    {
        _destination = destination;
        _isDirectory = isDirectory;
        _time = time;
        Path = PathFor(destination);
    }

    public string Path { get; }

    public static string PathFor(string destination) => destination + ".part";

    /// <summary>The <c>.part</c> of a file written by its caller, which makes room for it with <see cref="DiscardAsync"/>.</summary>
    public static PartDestination ForFile(string destination, TimeProvider time) => new(destination, isDirectory: false, time);

    /// <summary>Refuses an existing destination, removes a <c>.part</c> an earlier crash left, and makes room for the new one.</summary>
    public static async Task<PartDestination> PrepareAsync(string archivePath, string destination, bool isDirectory, TimeProvider time)
    {
        if (System.IO.Path.Exists(destination))
        {
            throw ArchiveException.For(ArchiveFailure.DestinationExists, archivePath, $"the destination {destination} already exists");
        }

        PartDestination part = new(destination, isDirectory, time);
        await part.DiscardAsync(CancellationToken.None);
        string? parent = System.IO.Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(parent))
        {
            _ = Directory.CreateDirectory(parent);
        }

        if (isDirectory)
        {
            _ = Directory.CreateDirectory(part.Path);
        }

        return part;
    }

    /// <summary>Moves the <c>.part</c> into place; a rename another program holds for a moment is tried again.</summary>
    public Task CommitAsync(CancellationToken cancellationToken) => HeldFileRetry.RetryWhileHeldAsync(Commit, _time, cancellationToken);

    /// <summary>Removes the <c>.part</c>, if any; a delete another program holds for a moment is tried again.</summary>
    public Task DiscardAsync(CancellationToken cancellationToken) => HeldFileRetry.RetryWhileHeldAsync(Discard, _time, cancellationToken);

    private void Commit()
    {
        if (_isDirectory)
        {
            Directory.Move(Path, _destination);
        }
        else
        {
            File.Move(Path, _destination);
        }
    }

    private void Discard()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
        else if (File.Exists(Path))
        {
            File.Delete(Path);
        }
    }
}
