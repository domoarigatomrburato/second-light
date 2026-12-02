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
    /// The report of <paramref name="committed"/>, as the uninstall says it: a line per entry <paramref name="outside"/> the game
    /// folder dropped, per entry released (one whose held file another program kept is said and left instead), per log of the
    /// DLSS 5 install taken back removed and per graphics preference put back; the changes outside the files not released kept.
    /// </summary>
    public UninstallFinished Say(InstallCommitted committed, IEnumerable<string> outside)
    {
        UninstallReport report = new(logger, lines);
        foreach (string path in outside)
        {
            report.Say(Texts.Format("UninstallLineOutside", path));
        }

        UninstallFinished finished = committed.Tail is { } tail ? SayTail(report, committed.Released, tail) : report.Finished(outsideKept: false);
        return finished with { Released = committed.Released };
    }

    // The entries released, but those whose held file another program kept, which are said and left; then the tail's own lines.
    private static UninstallFinished SayTail(UninstallReport report, IReadOnlyList<Undone> released, CommitTail tail)
    {
        HashSet<string> held = [with(StringComparer.OrdinalIgnoreCase), .. tail.HeldLeft.Select(RecordPaths.Key)];
        foreach (Undone done in released.Where(done => !held.Contains(RecordPaths.Key(done.Entry.Path))))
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

    /// <summary>A take-back that did not commit, as an uninstall's outcome.</summary>
    public static UninstallOutcome Stopped(InstallOutcome outcome) => outcome switch
    {
        InstallFailed failed => new UninstallFailed(failed.Note),
        InstallRefused { Reason: InstallRefusal.RecordUnreadable } refused => new UninstallRefused(UninstallRefusal.RecordUnreadable) { Problem = refused.Problem },
        InstallRefused { Reason: InstallRefusal.RecordOutsideGameFolder } => new UninstallRefused(UninstallRefusal.RecordOutsideGameFolder),
        InstallRefused { Reason: InstallRefusal.RemovalUnfinished } => new UninstallRefused(UninstallRefusal.RemovalUnfinished),
        InstallRefused => new UninstallRefused(UninstallRefusal.PlanConflict),
        _ => throw new InvalidOperationException($"a take-back does not end as {outcome}"),
    };
}
