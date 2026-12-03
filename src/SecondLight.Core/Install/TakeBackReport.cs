using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install;

/// <summary>What a layer's taking back says, as the uninstall would say it of the same entries, and what it ends as.</summary>
/// <param name="logger">Where each line is logged.</param>
/// <param name="lines">Where each line is said; null for nowhere.</param>
internal sealed class TakeBackReport(ILogger logger, IProgress<string>? lines)
{
    /// <summary>
    /// <paramref name="taken"/> as the uninstall says it: a refusal or a failure in its words, nothing taken back as nothing
    /// removed, and a commit as the uninstall reports it: a line per entry outside the game folder dropped, per entry released
    /// (one whose held file another program kept is said and left instead), per log of the DLSS 5 install taken back removed and
    /// per graphics preference put back; the changes outside the files not released kept.
    /// </summary>
    public UninstallOutcome Said(TakeBackOutcome taken) => taken switch
    {
        { BackupChanged: { } path } => new UninstallRefused(UninstallRefusal.BackupChanged) { Path = path },
        { Outcome: null } => UninstallFinished.Nothing,
        { Outcome: InstallCommitted committed } => Say(committed, taken.TakenBack.Outside),
        _ => Stopped(taken.Outcome),
    };

    // The lines of the entries outside dropped, then the commit's.
    private UninstallFinished Say(InstallCommitted committed, IEnumerable<string> outside)
    {
        UninstallReport report = new(logger, lines);
        foreach (string path in outside)
        {
            report.Say(Texts.Format("UninstallLineOutside", path));
        }

        return committed.Tail is { } tail ? SayTail(report, committed.Released, tail) : report.Finished(outsideKept: false);
    }

    // The entries released, but those whose held file another program kept, which are said and left; then the tail's own lines.
    private static UninstallFinished SayTail(UninstallReport report, IReadOnlyList<Undone> released, CommitTail tail)
    {
        HashSet<string> held = [with(RecordPaths.Comparer), .. tail.HeldLeft];
        foreach (Undone done in released.Where(done => !held.Contains(done.Entry.Path)))
        {
            report.Say(done);
        }

        foreach (string path in tail.HeldLeft)
        {
            report.Say(Texts.Format("UninstallLineStuck", path));
            report.Leave(path);
        }

        foreach (string removed in tail.Removed)
        {
            report.SayRemoved(removed);
        }

        foreach (GraphicsPreferenceEdit edit in tail.Restored)
        {
            report.SayPreference(edit);
        }

        return report.Finished(tail.OutsideKept);
    }

    /// <summary>A take-back that did not commit, or the record that refused it, as an uninstall's outcome.</summary>
    public static UninstallOutcome Stopped(InstallOutcome outcome) => outcome switch
    {
        InstallFailed failed => new UninstallFailed(failed.Note),
        InstallRefused refused => Refused(refused),
        _ => throw new InvalidOperationException($"a take-back does not end as {outcome}"),
    };

    /// <summary>A take-back refused before anything was written, in the uninstall's words.</summary>
    public static UninstallRefused Refused(InstallRefused refused) => refused switch
    {
        { Reason: InstallRefusal.RecordUnreadable } => new(UninstallRefusal.RecordUnreadable) { Problem = refused.Problem },
        { Reason: InstallRefusal.RecordOutsideGameFolder } => new(UninstallRefusal.RecordOutsideGameFolder),
        { Reason: InstallRefusal.RemovalUnfinished } => new(UninstallRefusal.RemovalUnfinished),
        _ => new(UninstallRefusal.PlanConflict),
    };
}
