using SecondLight.Core.Resources;
using SecondLight.Core.Routes;

namespace SecondLight.Core.Install;

/// <summary>A game to check: its install folder, and the game as read today, as an install would read it.</summary>
/// <param name="InstallFolder">The install folder, which holds the record.</param>
/// <param name="Facts">The game and the card today: what installing again would read.</param>
internal sealed record VersionCheckRequest(string InstallFolder, RouteFacts Facts);

/// <summary>What a check could do with a game's record.</summary>
public enum VersionCheckOutcome
{
    /// <summary>The record was read and compared.</summary>
    Checked,

    /// <summary>No record, or one holding no DLSS 5 install (the DLSS update alone wrote it): no route set up here.</summary>
    NoRecord,

    /// <summary>A record that cannot be read: nothing compared.</summary>
    Unreadable,

    /// <summary>An install or uninstall that did not finish: nothing compared until it is finished or undone.</summary>
    Interrupted,

    /// <summary>
    /// A record that reads, set up with a route or settings this version no longer knows: it cannot compare what installing
    /// again would take, so nothing is compared.
    /// </summary>
    ReplayUnknown,
}

/// <summary>How a recorded component stands against what installing again would take.</summary>
public enum ComponentStanding
{
    /// <summary>The same version.</summary>
    Current,

    /// <summary>A newer version would be installed.</summary>
    Behind,

    /// <summary>Another build, neither older nor newer by its numbers, or newer than what would be installed: never behind.</summary>
    Different,

    /// <summary>
    /// Not compared: the card's own build, the person's own files, a label that names no version, or a component installing
    /// again would not take.
    /// </summary>
    NotCompared,

    /// <summary>Its source could not say what installing again would take: left out of the counts.</summary>
    Unresolved,
}

/// <summary>One recorded component against what installing again would take.</summary>
/// <param name="Id">The component's id.</param>
/// <param name="Recorded">The version the record lists.</param>
/// <param name="Current">
/// The version installing again would take (the recorded one when it is the build the gather falls back to); null when not
/// compared or not resolved.
/// </param>
/// <param name="Standing">How the two stand.</param>
/// <param name="Note">Why it needs installing again beyond its numbers; null when nothing more is said.</param>
public sealed record CheckedComponent(string Id, string Recorded, string? Current, ComponentStanding Standing, string? Note)
{
    /// <summary>Whether it was compared: counted in the summary's components.</summary>
    public bool IsCompared => Standing is ComponentStanding.Current or ComponentStanding.Behind or ComponentStanding.Different;

    /// <summary>Whether it needs installing again: behind, or carrying a note.</summary>
    public bool IsStale => Standing == ComponentStanding.Behind || Note is not null;
}

/// <summary>Files the record lists that are gone from the folder, or changed since this tool wrote them.</summary>
/// <param name="Change">Gone (<see cref="VerifiedFile.Missing"/>) or changed (<see cref="VerifiedFile.Changed"/>).</param>
/// <param name="Count">How many.</param>
/// <param name="Names">Up to three of their paths, relative to the game folder, in the record's order.</param>
public sealed record FolderLine(VerifiedFile Change, int Count, IReadOnlyList<string> Names)
{
    /// <summary>The line as the person reads it.</summary>
    public string Text => Texts.Format(Change == VerifiedFile.Missing ? "VersionFilesMissing" : "VersionFilesChanged", Count);
}

/// <summary>One game's check.</summary>
/// <param name="InstallFolder">The install folder checked.</param>
/// <param name="Outcome">Whether its record was compared.</param>
/// <param name="Components">One per component the record lists, in its order; empty unless <see cref="VersionCheckOutcome.Checked"/>.</param>
/// <param name="Files">The folder's files against the record, at most one line per change; empty unless checked.</param>
public sealed record GameVersions(string InstallFolder, VersionCheckOutcome Outcome, IReadOnlyList<CheckedComponent> Components, IReadOnlyList<FolderLine> Files)
{
    /// <summary>The "update (n)" count: each component that needs installing again, and each files line.</summary>
    public int UpdateCount => Components.Count(component => component.IsStale) + Files.Count;

    /// <summary>
    /// The summary line: for a checked record, over the compared components, or with none stale and files gone or changed, the
    /// files lines' texts joined by <c>; </c>; with the record's replay unknown, that it cannot compare; otherwise that nothing
    /// recorded is checked.
    /// </summary>
    public string Summary => Outcome switch
    {
        VersionCheckOutcome.Checked => Compared(),
        VersionCheckOutcome.ReplayUnknown => Texts.Text("VersionReplayUnknown"),

        // NoRecord, Unreadable, Interrupted: no record, an unreadable one, an open transaction; nothing recorded is checked.
        _ => Texts.Text("VersionNothingToCheck"),
    };

    // Files gone or changed are what needs saying when no component is stale.
    private string Compared()
    {
        int compared = Components.Count(component => component.IsCompared);
        int stale = Components.Count(component => component.IsStale);
        return stale == 0 && Files.Count > 0 ? string.Join("; ", Files.Select(line => line.Text))
            : compared == 0 ? Texts.Text("VersionNothingToCheck")
            : stale == 0 ? Texts.Format("VersionAllCurrent", compared)
            : Components.Any(component => component.Note is not null) ? Texts.Format("VersionNeedInstalling", stale, compared)
            : Texts.Format("VersionNewer", stale, compared);
    }
}
