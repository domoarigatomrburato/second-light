using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.Archives;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The checks a transaction and its preview make before anything is written: a record it can read and that belongs
/// to this game folder, a plan whose every path stays inside the game folder, named once, and the registry and
/// layer folder its layer and graphics preference steps need.
/// </summary>
internal static class InstallChecks
{
    /// <summary>
    /// Why the plan cannot run over <paramref name="recorded"/> with <paramref name="shared"/>; null when it can. Asked alike by
    /// the preview and the transaction.
    /// </summary>
    public static InstallRefused? RefusalOf(InstallPlan plan, RecordedInstall? recorded, SharedPlaces? shared)
    {
        InstallPaths paths = new(plan.GameFolder);
        if ((RecordRefusal(paths, recorded) ?? ReplayRefusal(plan, recorded)) is { } refused)
        {
            return refused;
        }

        if (!paths.Contains(plan.InstallFolder) || !plan.Groups.SelectMany(group => group.Steps).All(step => IsInside(paths, step)))
        {
            return new(InstallRefusal.PathOutsideGameFolder);
        }

        return Conflicts(plan, paths, recorded) ? new(InstallRefusal.PlanConflict) : SharedRefusal(plan, shared);
    }

    /// <summary>
    /// <paramref name="refused"/>, with the reason logged when it refuses a record set up with a route or settings this version
    /// no longer knows: the person was told only to uninstall first.
    /// </summary>
    public static InstallRefused? Logged(InstallRefused? refused, InstallPlan plan, RecordedInstall? recorded, ILogger logger)
    {
        if (refused?.Reason == InstallRefusal.ReplayUnknown)
        {
            InstallReplay.LogUnknown(logger, plan.InstallFolder, recorded, "an install over it is refused");
        }

        return refused;
    }

    /// <summary>Why the folder's record refuses any transaction: it cannot be read, or names a game folder outside <paramref name="paths"/>; null when it does not.</summary>
    public static InstallRefused? RecordRefusal(InstallPaths paths, RecordedInstall? recorded)
    {
        if (recorded is { Record: null } unreadable)
        {
            return new(InstallRefusal.RecordUnreadable) { Problem = unreadable.Problem };
        }

        return recorded is { GameFolder: { } recordedFolder } && !paths.Contains(recordedFolder)
            ? new(InstallRefusal.RecordOutsideGameFolder)
            : null;
    }

    /// <summary>
    /// Why an install cannot go over the folder's installed record, or the one an open install rolls back to: its replay (the
    /// route, the settings, the game's facts) no longer reads, so the install it would update, reinstall or switch from is not
    /// known; null when it reads or there is none. Refused before the open install is recovered, as the preview refuses it. A plan
    /// that leaves no DLSS 5 install (a DLSS update's, which carries the replay unread; the DLSS 5 install taken back) is not.
    /// </summary>
    private static InstallRefused? ReplayRefusal(InstallPlan plan, RecordedInstall? recorded) =>
        !plan.Kind.InstallsDlss5 || InstallReplay.UnknownBeneath(recorded) is null ? null : new(InstallRefusal.ReplayUnknown);

    /// <summary>
    /// Why the plan cannot run with <paramref name="shared"/>: it registers a layer with no registry or layer folder, or sets
    /// a graphics preference with no registry; null when it can. Such a step is never skipped silently.
    /// </summary>
    private static InstallRefused? SharedRefusal(InstallPlan plan, SharedPlaces? shared)
    {
        IEnumerable<PlanStep> steps = plan.Groups.SelectMany(group => group.Steps);
        bool unplaced = steps.Any(step => step switch
        {
            RegisterLayer => shared?.LayerFolder is null,
            SetGraphicsPreference => shared is null,
            _ => false,
        });
        return unplaced ? new(InstallRefusal.SharedPlacesMissing) : null;
    }

    // The DLSS update replaces files that exist: the folders it would create are a DLSS 5 install's, and so are its entries.
    private static bool UpdateConflicts(PlanStep step, string full, PriorInstall prior) =>
        prior.At(full) is { Entry.Layer: RecordLayer.Dlss5 } || (step is not RecordedEntryStep && !Directory.Exists(Path.GetDirectoryName(full)));

    private static bool IsInside(InstallPaths paths, PlanStep step)
    {
        try
        {
            return !step.NamesPath || paths.Contains(step.FullIn(paths));
        }
        catch (UnsafePathException)
        {
            return false;
        }
    }

    // One path named twice, or kept when the previous install does not list it, or a DLSS update's naming a DLSS 5 install's
    // entry, which it never takes over, or a file in a folder that is not there, which it never creates; one layer, or one program's graphics preference, named twice. The resolver logs the entries leading outside the game folder; this check only reads the
    // previous install.
    private static bool Conflicts(InstallPlan plan, InstallPaths paths, RecordedInstall? recorded)
    {
        var prior = PriorInstall.Of(recorded, paths, NullLogger.Instance);
        HashSet<string> named = [with(StringComparer.OrdinalIgnoreCase)];
        HashSet<string> shared = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (PlanStep step in plan.Groups.SelectMany(group => group.Steps))
        {
            if (step.SharedKeyIn(paths) is { } key)
            {
                if (!shared.Add(key))
                {
                    return true;
                }

                continue;
            }

            string full = step.FullIn(paths);
            if (!named.Add(full) || (step is RecordedEntryStep && prior.At(full) is null) || (plan.Kind.ChecksUpdateConflicts && UpdateConflicts(step, full, prior)))
            {
                return true;
            }
        }

        return false;
    }
}
