using SecondLight.Core.Records;
using SecondLight.Core.Resources;
using SecondLight.Core.Storage;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The real disk, remembering the first change Windows refused: the file it was to replace and why, so a rolled-back job can
/// name it ("Windows refused to replace <c>path</c> (<c>reason</c>)").
/// </summary>
internal sealed class RefusedChange
{
    private readonly Lock _gate = new();

    public RefusedChange() =>
        Seam = DiskSeam.Real with
        {
            Move = (from, to) => Watch(from, to, () => DiskSeam.Real.Move(from, to)),
            Delete = path => Watch(path, null, () => DiskSeam.Real.Delete(path)),
            Replace = (from, to) => Watch(to, null, () => DiskSeam.Real.Replace(from, to)),
        };

    /// <summary>The disk the job's changes go through.</summary>
    public DiskSeam Seam { get; }

    /// <summary>The full path of the first file whose change was refused; null when none was.</summary>
    public string? Path { get; private set; }

    /// <summary>Windows' reason for the first refusal.</summary>
    public string Reason { get; private set; } = "";

    /// <summary>Whether the first refusal was the game's file taking its backup name: install's own text says that one.</summary>
    public bool WasBackup { get; private set; }

    /// <summary>
    /// The text of a job that rolled back whole after the refusal: <paramref name="textId"/> naming the file relative to
    /// <paramref name="gameFolder"/>; null when no change was refused, or it was a backup.
    /// </summary>
    public string? Text(string gameFolder, string textId) =>
        Path is { } path && !WasBackup ? Texts.Format(textId, RecordPaths.KeyBelow(gameFolder, path) ?? path, Reason) : null;

    private void Watch(string path, string? destination, Action change)
    {
        try
        {
            change();
        }
        catch (Exception refused) when (refused is IOException or UnauthorizedAccessException)
        {
            lock (_gate)
            {
                if (Path is null)
                {
                    Path = path;
                    Reason = refused.Message;
                    WasBackup = destination?.EndsWith(RecordNames.BackupSuffix, StringComparison.OrdinalIgnoreCase) == true;
                }
            }

            throw;
        }
    }
}
