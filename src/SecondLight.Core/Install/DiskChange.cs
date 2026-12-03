using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>One change on disk an install makes, as data: <see cref="InstallDisk.RunAsync"/> makes it, <see cref="Steps"/> predicts it.</summary>
internal abstract record DiskChange
{
    /// <summary>The write steps the change is told as, a delete clearing read-only first when <paramref name="isReadOnly"/> says the file is.</summary>
    public abstract IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly);
}

/// <summary>A rename to a name that must be free.</summary>
internal sealed record MoveFile(string From, string To) : DiskChange
{
    public override IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly) => [new(WriteKind.Move, From, To)];
}

/// <summary>A game's file renamed to its backup name; a failure is a backup that could not be made.</summary>
internal sealed record BackUpFile(string From, string To) : DiskChange
{
    public override IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly) => [new(WriteKind.Move, From, To)];
}

/// <summary>
/// A file written, checked against its facts before it takes its name: where nothing is, or <see cref="Over"/> the file there.
/// </summary>
internal sealed record WriteFile(string Path, FileFacts Facts, FileSource Source) : DiskChange
{
    /// <summary>Whether it is written over the file there, renamed over it in one step (a config file the person owns, edited).</summary>
    public bool Over { get; init; }

    /// <summary>The step it is told as: a create, or a replace when <see cref="Over"/>.</summary>
    public WriteKind Kind => Over ? WriteKind.Replace : WriteKind.Create;

    public override IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly) => [new(Kind, Path)];

    /// <summary>
    /// <paramref name="replace"/>, renaming the temporary file over the person's, with the person's file attributes (hidden,
    /// read-only, and the rest) carried onto the new file; read-only is cleared for the rename and set again after it.
    /// </summary>
    public static Action<string, string> KeepingAttributes(Action<string, string> replace) => (temporary, target) =>
    {
        FileAttributes kept = File.GetAttributes(target);
        File.SetAttributes(target, kept & ~FileAttributes.ReadOnly);
        try
        {
            replace(temporary, target);
        }
        finally
        {
            File.SetAttributes(target, kept);
        }
    };
}

/// <summary>A file deleted, its read-only attribute cleared first.</summary>
internal sealed record DeleteFile(string Path) : DiskChange
{
    public override IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly) =>
        isReadOnly(Path) ? [new(WriteKind.SetAttributes, Path), new(WriteKind.Delete, Path)] : [new(WriteKind.Delete, Path)];
}

internal sealed record CreateFolderChange(string Path) : DiskChange
{
    public override IEnumerable<WriteStep> Steps(Func<string, bool> isReadOnly) => [new(WriteKind.CreateFolder, Path)];
}
