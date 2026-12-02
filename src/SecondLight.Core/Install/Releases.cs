using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>What a committed install releases of the one it replaced: the registrations, graphics preferences and config edits it no longer relies on.</summary>
internal static class Releases
{
    /// <summary>
    /// The committed form of <paramref name="record"/>: installed, the previous install dropped, and what it releases of it kept
    /// until it is. <paramref name="prior"/> gives the previous install's config edits, its own and those it still released,
    /// relative to the record's game folder: a key this run set again over the previous one's edit keeps that edit under its own (<see cref="ConfigEdit.Earlier"/>),
    /// so uninstall puts back both; a key only the previous one set is released.
    /// </summary>
    public static InstallRecord Committed(InstallRecord record, PriorInstall prior)
    {
        IReadOnlyList<ConfigEdit> previousEdits = prior.ConfigEdits;
        SharedRelease? leftover = record.Previous is { } previous ? Leftover(previous, record) : null;
        ConfigEdit[] released = [.. previousEdits.Concat(prior.ReleasingEdits).Where(edit => !record.ConfigEdits.Any(edit.IsAt))];
        return record with
        {
            State = RecordState.Installed,
            Previous = null,
            ConfigEdits = [.. record.ConfigEdits.Select(edit => previousEdits.FirstOrDefault(edit.IsAt) is { } earlier && !earlier.Equals(edit) ? edit with { Earlier = earlier } : edit)],
            Releasing = released.Length == 0 ? leftover : (leftover ?? new([], [])) with { ConfigEdits = released },
        };
    }

    /// <summary>
    /// What <paramref name="from"/> made outside the game folder, and still had to release, that <paramref name="kept"/> does not
    /// rely on: the registrations it does not list, and the graphics preferences of programs it holds none for, compared as
    /// resolved paths; null when nothing.
    /// </summary>
    public static SharedRelease? Leftover(InstallRecord from, InstallRecord kept)
    {
        LayerRegistration[] registrations =
        [
            .. from.Registrations.Concat(from.Releasing?.Registrations ?? [])
                .Where(registration => !LayerDependents.Names(kept.Registrations, registration)),
        ];
        GraphicsPreferenceEdit[] preferences =
        [
            .. from.GraphicsPreferences.Concat(from.Releasing?.GraphicsPreferences ?? [])
                .Where(edit => !kept.GraphicsPreferences.Any(held => SharedPaths.Same(held.Program, edit.Program))),
        ];
        return registrations.Length + preferences.Length > 0 ? new(registrations, preferences) : null;
    }

    /// <summary>
    /// Releases what the committed <paramref name="record"/> still has to through <paramref name="undo"/>, and saves it with only
    /// what could not be released left (none: no <see cref="InstallRecord.Releasing"/>); unsaved when nothing could be released.
    /// Each graphics preference put back is told to <paramref name="restored"/>.
    /// </summary>
    public static async Task<InstallRecord> ReleaseAsync(InstallRecord record, InstallDisk disk, string installFolder, OutsideUndo undo, Action<GraphicsPreferenceEdit>? restored = null)
    {
        if (record.Releasing is not { } releasing)
        {
            return record;
        }

        InstallRecord released = record with { Releasing = await undo.ReleaseAsync(releasing, restored) };
        if (released.Releasing is not null && !OutsideChanges.Undid(record, released))
        {
            return record;
        }

        await disk.SaveRecordAsync(installFolder, released, CancellationToken.None);
        return released;
    }
}
