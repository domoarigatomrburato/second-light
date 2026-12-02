using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// The record an install's journal opens with, by the plan's layer (install.md, "Layers"), and what the install says for its
/// report: state <see cref="RecordState.Installing"/>, the entries carried first, the previous record whole.
/// </summary>
internal static class JournalOpening
{
    /// <summary>
    /// <paramref name="groups"/>, under the record the journal opens with; the report says the record's notes and warnings for a
    /// route plan, its own for a DLSS update's, which keeps the record's.
    /// </summary>
    public static ResolvedInstall Resolved(InstallPlan plan, InstallPaths paths, PriorInstall prior, ResolvedSteps steps, IReadOnlyList<ResolvedGroup> groups)
    {
        string installFolder = Path.GetFullPath(plan.InstallFolder);
        InstallRecord opening = Of(plan, prior, paths.Relative(installFolder), steps.Files.Carried, steps.Configs, steps.Files.BackupNotes, steps.Shared);
        bool route = plan.Layer == RecordLayer.Dlss5;
        return new(paths, installFolder, opening, steps.Configs.Rewritten(groups))
        {
            Layer = plan.Layer,
            Notes = route ? opening.Notes : [.. plan.Header.Notes, .. steps.Files.BackupNotes],
            Warnings = route ? opening.Warnings : plan.Header.Warnings,
            Released = steps.Files.Releases.Released,
        };
    }

    /// <summary>
    /// The opening record of <paramref name="plan"/> over <paramref name="prior"/>, with <paramref name="carried"/> as its first
    /// entries. A route plan's holds its header's parts (its config edits only as <paramref name="configs"/> carries them, its
    /// notes with <paramref name="backupNotes"/>, and what <paramref name="shared"/> said) and the previous install's created
    /// folders; one with no replay (the DLSS 5 install taken back) holds none of them. A DLSS update plan's keeps every part of
    /// the previous record but its entries as it is, the replay unread.
    /// </summary>
    public static InstallRecord Of(InstallPlan plan, PriorInstall prior, string installFolder, IReadOnlyList<RecordEntry> carried, ConfigSteps configs, IReadOnlyList<string> backupNotes, SharedSteps? shared)
    {
        if (plan.Layer == RecordLayer.DlssUpdate)
        {
            return prior.Record is { } record ? Updated(record, prior, plan.Header, installFolder, carried) : Fresh(plan.Header, installFolder, carried, []) with { Notes = [], Warnings = [], Skipped = [] };
        }

        PlanHeader header = plan.Header;
        InstallRecord opening = Fresh(header, installFolder, carried, header.Replay is null ? [] : prior.CreatedRelative) with { Previous = prior.Record };
        if (header.Replay is not { } replay)
        {
            return opening;
        }

        opening = configs.Carrying(replay.Onto(opening)) with { Notes = [.. header.Notes, .. backupNotes] };
        return shared?.Annotated(opening) ?? opening;
    }

    // Config edits, registrations and graphics preferences are a route plan's to journal again; the rest are released at commit.
    private static InstallRecord Fresh(PlanHeader header, string installFolder, IReadOnlyList<RecordEntry> carried, IReadOnlyList<string> createdFolders) => new(
        InstallRecords.Format,
        header.ToolVersion,
        RecordState.Installing,
        installFolder,
        new RecordedGame(header.Executables),
        header.Components,
        carried,
        [],
        [],
        [],
        createdFolders,
        header.Notes,
        header.Warnings,
        header.Skipped);

    // A DLSS update over a record: the DLSS 5 install's parts kept, and its tool version and executables; over a record holding no
    // DLSS 5 install, the update's build and its game's executable added to those listed.
    private static InstallRecord Updated(InstallRecord record, PriorInstall prior, PlanHeader header, string installFolder, IReadOnlyList<RecordEntry> carried)
    {
        bool dlss5 = !InstallReplay.Read(record).None;
        return record with
        {
            FormatVersion = InstallRecords.Format,
            ToolVersion = dlss5 ? record.ToolVersion : header.ToolVersion,
            State = RecordState.Installing,
            InstallFolder = installFolder,
            Game = dlss5 ? record.Game : record.Game with { Executables = [.. record.Game.Executables.Union(header.Executables, StringComparer.OrdinalIgnoreCase)] },
            Entries = carried,
            ConfigEdits = prior.ConfigEdits,
            CreatedFolders = prior.CreatedRelative,
            Releasing = null,
            RollingBack = false,
            Previous = record,
        };
    }
}

/// <summary>What a resolution's steps decided, which the opening record and the report say.</summary>
/// <param name="Files">The file steps: the entries carried, those released, and what the backups said.</param>
/// <param name="Configs">The config edits.</param>
/// <param name="Shared">The shared steps; null when there are none.</param>
internal sealed record ResolvedSteps(FileSteps Files, ConfigSteps Configs, SharedSteps? Shared);
