using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install;

/// <summary>
/// One uninstall's report, with a record or by known names alike: a line per item, how many it removed or
/// put back, and which items are left.
/// </summary>
/// <param name="logger">Where each line is logged.</param>
/// <param name="lines">Where each line is said as it is reached; null for nowhere.</param>
internal sealed partial class UninstallReport(ILogger logger, IProgress<string>? lines)
{
    private readonly List<string> _lines = [];
    private readonly HashSet<string> _left = [with(StringComparer.OrdinalIgnoreCase)];
    private int _removed;

    /// <summary>Says <paramref name="line"/>; when it <paramref name="counts"/>, as an item removed or put back.</summary>
    public void Say(string? line, bool counts = false)
    {
        if (line is null)
        {
            return;
        }

        _lines.Add(line);
        LogLine(logger, line);
        lines?.Report(line);
        _removed += counts ? 1 : 0;
    }

    /// <summary>Says what became of an entry, as <see cref="LineOf"/> words it.</summary>
    public void Say(Undone done)
    {
        (string? line, bool counts) = LineOf(done);
        Say(line, counts);
    }

    /// <summary>Says a graphics preference put back, as an item: the install's <c>outside</c> line promised it.</summary>
    public void SayPreference(GraphicsPreferenceEdit edit) => Say(Texts.Format("UninstallLinePreference", Path.GetFileName(edit.Program)), counts: true);

    /// <summary>Says a file the install left beside its entries removed (a log), as an item; <paramref name="relative"/> to the game folder.</summary>
    public void SayRemoved(string relative) => Say(Texts.Format("UninstallLineRemoved", relative), counts: true);

    /// <summary>Counts the item at <paramref name="path"/> as left, once however often it is named.</summary>
    public void Leave(string path) => _left.Add(RecordPaths.Key(path));

    /// <summary>
    /// Makes <paramref name="change"/> to the item at <paramref name="path"/>. When another program holds its file,
    /// the item is said and counted as left.
    /// </summary>
    /// <returns>Whether the change went ahead.</returns>
    /// <exception cref="IOException">The change failed other than by a held file.</exception>
    public async Task<bool> TryAsync(string path, Func<Task> change)
    {
        try
        {
            await change();
            return true;
        }
        catch (FileHeldException)
        {
            Say(Texts.Format("UninstallLineStuck", path));
            Leave(path);
            return false;
        }
    }

    /// <summary>The line an uninstall says of <paramref name="done"/>, and whether it counts as an item removed or put back; no line for an entry already gone.</summary>
    private static (string? Line, bool Counts) LineOf(Undone done)
    {
        ArgumentNullException.ThrowIfNull(done);
        string path = done.Entry.Path;
        return done.Result switch
        {
            UndoResult.Done => (Texts.Format("UninstallLineRemoved", path), true),
            UndoResult.Restored or UndoResult.AlreadyOriginal => (Texts.Format("UninstallLineRestored", path), true),
            UndoResult.OriginalGone => (Texts.Format("UninstallLineOriginalGone", path), true),
            UndoResult.LeftChanged => (Texts.Format("UninstallLineChanged", path), false),
            UndoResult.Superseded => (done.Note, false),
            UndoResult.Stuck => (Texts.Format("UninstallLineStuck", path), false),
            UndoResult.RestoreFailed => (Texts.Format("UninstallLineRestoreFailed", path), false),
            UndoResult.BackupLeft => (Texts.Format("UninstallLineBackupLeft", path, path + done.Entry.Original?.Suffix), false),
            _ => (null, false),
        };
    }

    /// <summary>What the uninstall came to, as reported so far.</summary>
    public UninstallFinished Finished(bool outsideKept) => new(_removed, [.. _lines], _left.Count) { OutsideKept = outsideKept };

    [LoggerMessage(Level = LogLevel.Information, Message = "Uninstall: {Line}")]
    private static partial void LogLine(ILogger logger, string line);
}
