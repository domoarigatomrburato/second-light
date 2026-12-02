using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// Every change an install, its commit and its rollback make on disk, each told to the write steps just
/// before it is made. Renames and deletes are retried while another program holds the file; a file still
/// held after that is a <see cref="FileHeldException"/>, and a full drive, however it was wrapped, a
/// <see cref="DiskFullException"/> naming the path.
/// </summary>
/// <param name="records">Saves the record.</param>
/// <param name="steps">Told before each change; tests crash or fill the drive there.</param>
/// <param name="time">The clock the retries wait on.</param>
/// <param name="seam">The rename, delete and flush the changes go through.</param>
/// <param name="entryDeleteWaits">The waits between the tries of an entry's delete (<see cref="DeleteEntryAsync"/>) another program holds.</param>
internal sealed class InstallDisk(InstallRecords records, IWriteSteps steps, TimeProvider time, DiskSeam seam, IReadOnlyList<TimeSpan> entryDeleteWaits)
{
    /// <summary>A disk whose every held file is tried with the atomic write's waits: a moment, five times.</summary>
    public InstallDisk(InstallRecords records, IWriteSteps steps, TimeProvider time, DiskSeam seam)
        : this(records, steps, time, seam, HeldFileRetry.HeldWaits)
    {
    }

    /// <summary>How many changes other than a record save went ahead.</summary>
    public int Changes { get; private set; }

    /// <summary>Whether any change other than a record save went ahead.</summary>
    public bool Changed => Changes > 0;

    /// <summary>Makes <paramref name="change"/>.</summary>
    /// <exception cref="BackupFailedException">A game's file could not be renamed to its backup name.</exception>
    /// <exception cref="NotVerifiedException">The bytes written are not the verified ones.</exception>
    /// <exception cref="ExplainedException">Windows refused a registry change, or another program holds a file of the layer folder.</exception>
    public Task RunAsync(DiskChange change, CancellationToken cancellationToken) => change switch
    {
        RegistryChange registry => DoAsync(new(registry.Kind, registry.Place), registry.ApplyAsync),
        WriteLayerFile layer => WriteOverAsync(layer, cancellationToken),
        MoveFile move => MoveAsync(move.From, move.To, cancellationToken),
        BackUpFile backup => BackUpAsync(backup.From, backup.To, cancellationToken),
        WriteFile write => WriteAsync(write, cancellationToken),
        DeleteFile delete => DeleteAsync(delete.Path, cancellationToken),
        CreateFolderChange folder => CreateFolderAsync(folder.Path),
        _ => throw new NotSupportedException($"no such change: {change}"),
    };

    /// <summary>Saves <paramref name="record"/> as the record of <paramref name="installFolder"/>.</summary>
    public Task SaveRecordAsync(string installFolder, InstallRecord record, CancellationToken cancellationToken) =>
        DoAsync(new(WriteKind.SaveRecord, InstallRecords.PathOf(installFolder)), () => records.SaveAsync(installFolder, record, seam, cancellationToken));

    /// <summary>Removes the record of <paramref name="installFolder"/>.</summary>
    public Task DeleteRecordAsync(string installFolder, CancellationToken cancellationToken) =>
        DoAsync(new(WriteKind.Delete, InstallRecords.PathOf(installFolder)), () => InstallRecords.DeleteAsync(installFolder, cancellationToken));

    /// <summary>Renames <paramref name="from"/> to <paramref name="to"/>, which must not exist.</summary>
    public Task MoveAsync(string from, string to, CancellationToken cancellationToken) =>
        DoAsync(new(WriteKind.Move, from, to), () => RetryAsync(() => seam.Move(from, to), HeldFileRetry.HeldWaits, cancellationToken));

    /// <summary>Renames <paramref name="from"/> over <paramref name="to"/> in one step, replacing the file there.</summary>
    public Task ReplaceAsync(string from, string to) =>
        DoAsync(new(WriteKind.Replace, from, to), () => RetryAsync(() => seam.Replace(from, to), HeldFileRetry.HeldWaits, CancellationToken.None));

    /// <summary>Puts <paramref name="from"/> back at <paramref name="to"/>: over the file there in one step, else by a rename.</summary>
    public Task PutBackAsync(string from, string to) => new FileInfo(to).Exists ? ReplaceAsync(from, to) : MoveAsync(from, to, CancellationToken.None);

    /// <summary>Deletes the file at <paramref name="path"/>, clearing its read-only attribute first; a file already gone is deleted.</summary>
    public Task DeleteAsync(string path, CancellationToken cancellationToken) => DeleteAsync(path, HeldFileRetry.HeldWaits, cancellationToken);

    /// <summary>Deletes an entry's file at <paramref name="path"/> as <see cref="DeleteAsync(string, CancellationToken)"/> does, trying a held file with the entry waits.</summary>
    public Task DeleteEntryAsync(string path) => DeleteAsync(path, entryDeleteWaits, CancellationToken.None);

    private async Task DeleteAsync(string path, IReadOnlyList<TimeSpan> waits, CancellationToken cancellationToken)
    {
        FileInfo file = new(path);
        if (!file.Exists)
        {
            return;
        }

        if (file.IsReadOnly)
        {
            await DoAsync(new(WriteKind.SetAttributes, path), () =>
            {
                Gone(() => file.IsReadOnly = false);
                return Task.CompletedTask;
            });
        }

        await DoAsync(new(WriteKind.Delete, path), () => RetryAsync(() => Gone(() => seam.Delete(path)), waits, cancellationToken));
    }

    /// <summary>Removes the empty folder at <paramref name="path"/>.</summary>
    public Task DeleteFolderAsync(string path) =>
        DoAsync(new(WriteKind.Delete, path), () =>
        {
            Directory.Delete(path, recursive: false);
            return Task.CompletedTask;
        });

    // The game's file renamed to its backup name; a failure is a backup that could not be made.
    private async Task BackUpAsync(string from, string to, CancellationToken cancellationToken)
    {
        try
        {
            await MoveAsync(from, to, cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw new BackupFailedException(from, failure);
        }
    }

    // Written through a temporary file, hashed as it is copied, which takes the name through move only with the facts
    // expected; told to the write steps as kind.
    private Task WriteAsync(string path, FileFacts facts, FileSource source, Action<string, string> move, WriteKind kind, CancellationToken cancellationToken)
    {
        FileFacts? copied = null;
        return DoAsync(new(kind, path), () => seam.WriteAsync(
            path,
            async (stream, token) => copied = await source.CopyToAsync(stream, token),
            (_, _) => facts.Matches(copied) ? Task.CompletedTask : throw new NotVerifiedException(path),
            time,
            move,
            cancellationToken));
    }

    private Task RetryAsync(Action change, IReadOnlyList<TimeSpan> waits, CancellationToken cancellationToken) =>
        HeldFileRetry.RetryWhileHeldAsync(change, waits, time, cancellationToken);

    // A new file takes its name by a move to a free name; one written over the file there, by a replace.
    private Task WriteAsync(WriteFile write, CancellationToken cancellationToken) =>
        WriteAsync(write.Path, write.Facts, write.Source, write.Kind == WriteKind.Replace ? WriteFile.KeepingAttributes(seam.Replace) : seam.Move, write.Kind, cancellationToken);

    // A layer file is written over what is there; held by a running program, it says so as a layer file.
    private async Task WriteOverAsync(WriteLayerFile layer, CancellationToken cancellationToken)
    {
        try
        {
            await WriteAsync(layer.Path, layer.Facts, layer.Source, seam.Replace, WriteKind.Replace, cancellationToken);
        }
        catch (FileHeldException held)
        {
            throw layer.Held(held);
        }
    }

    private Task CreateFolderAsync(string path) =>
        DoAsync(new(WriteKind.CreateFolder, path), () =>
        {
            _ = Directory.CreateDirectory(path);
            return Task.CompletedTask;
        });

    // A file another step or program removed meanwhile is as good as deleted.
    private static void Gone(Action change)
    {
        try
        {
            change();
        }
        catch (Exception gone) when (gone is FileNotFoundException or DirectoryNotFoundException)
        {
        }
    }

    private async Task DoAsync(WriteStep step, Func<Task> change)
    {
        try
        {
            steps.Before(step);
            if (step.Kind != WriteKind.SaveRecord)
            {
                Changes++;
            }

            await change();
        }
        catch (Exception failure) when (ChangeFailures.Named(failure, step.Path) is { } named)
        {
            throw named;
        }
    }
}

/// <summary>A change's failure as the install reads it, naming the file: a full drive, a file held, or a change Windows refused.</summary>
internal static class ChangeFailures
{
    /// <summary><paramref name="failure"/> of the change to <paramref name="path"/> wrapped to name it; null to let it go as it is.</summary>
    public static Exception? Named(Exception failure, string path) => failure switch
    {
        _ when IoErrors.IsDiskFull(failure) && ExceptionChain.Find<DiskFullException>(failure) is null => new DiskFullException(path, null, failure),
        _ when HeldFileRetry.IsHeld(failure) => new FileHeldException(path, failure),
        IOException refused when IsWindowsRefusal(refused) => new ChangeRefusedException(path, refused),
        _ => null,
    };

    // Windows' own refusal, not one of the install's failures that already say what they are, nor a file gone meanwhile.
    private static bool IsWindowsRefusal(IOException failure) =>
        failure.GetType().Assembly != typeof(ChangeFailures).Assembly && failure is not (FileNotFoundException or DirectoryNotFoundException);
}

/// <summary>A change Windows refused for another reason than a held file or a full drive: the failure names the file, Windows' message unchanged.</summary>
internal sealed class ChangeRefusedException(string path, IOException innerException) : IOException(innerException.Message, innerException)
{
    /// <summary>The file.</summary>
    public string FilePath { get; } = path;
}

/// <summary>A file another program held through every try: the install fails as locked, naming it.</summary>
internal sealed class FileHeldException(string path, Exception innerException)
    : IOException($"{path} is held by another program: {innerException.Message}", innerException)
{
    /// <summary>The file.</summary>
    public string FilePath { get; } = path;
}

/// <summary>A game's file that could not be backed up: it was left as it is, and the install stops.</summary>
internal sealed class BackupFailedException(string path, Exception innerException)
    : IOException($"{path} could not be backed up: {innerException.Message}", innerException)
{
    /// <summary>The file.</summary>
    public string FilePath { get; } = path;
}

/// <summary>A file whose bytes, written to their temporary name, are not the verified ones: it does not take its name.</summary>
internal sealed class NotVerifiedException(string path) : IOException($"{path}: the bytes written are not the verified ones")
{
    /// <summary>The file.</summary>
    public string FilePath { get; } = path;
}

/// <summary>
/// A layer's taking back met a backup to put back that is not the file recorded, beside a file that is not the game's original
/// again: refused before the journal, nothing written (dlss-updates.md, "Restore original").
/// </summary>
internal sealed class BackupChangedException(string path) : IOException($"{path}: its backup is not the file that was recorded")
{
    /// <summary>The entry's path, relative to the game folder.</summary>
    public string EntryPath { get; } = path;
}
