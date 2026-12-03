namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The words of one DLSS job (the update, restore original), by text id: a program running, a change Windows refused, and whether
/// the job takes a layer back, whose record and changed backup refusals are said in the uninstall's words.
/// </summary>
/// <param name="RunningId">The refusal while a program from the game's folders runs, naming the program.</param>
/// <param name="ReplaceRefusedId">A change Windows refused, naming the file and Windows' reason.</param>
/// <param name="TakesBack">Whether the job takes a layer back.</param>
internal sealed record JobWording(string RunningId, string ReplaceRefusedId, bool TakesBack)
{
    /// <summary>The update's words.</summary>
    public static JobWording Update { get; } = new("DlssUpdateRunning", "DlssUpdateReplaceRefused", TakesBack: false);

    /// <summary>Restore original's words.</summary>
    public static JobWording Restore { get; } = new("DlssRestoreRunning", "DlssRestoreReplaceRefused", TakesBack: true);
}
