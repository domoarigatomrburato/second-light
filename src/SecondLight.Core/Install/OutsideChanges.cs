using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>
/// Undoes what an install recorded outside the game folder: the Windows graphics preference and the shared layer
/// registrations (config keys, in the game folder's files, go back through <see cref="ConfigEditUndo"/>). Uninstall calls it
/// at its step 5; each list gives back what it could not undo, which stays on the record.
/// </summary>
internal interface IOutsideChanges
{
    /// <summary>Puts back the graphics preference values of <paramref name="preferences"/>, telling <paramref name="restored"/> each one it changed.</summary>
    /// <returns>The values left as they are.</returns>
    Task<IReadOnlyList<GraphicsPreferenceEdit>> UndoGraphicsPreferencesAsync(IReadOnlyList<GraphicsPreferenceEdit> preferences, Action<GraphicsPreferenceEdit>? restored, CancellationToken cancellationToken);

    /// <summary>Removes the registrations of <paramref name="registrations"/> no other install needs.</summary>
    /// <returns>The registrations left as they are.</returns>
    Task<IReadOnlyList<LayerRegistration>> UndoRegistrationsAsync(IReadOnlyList<LayerRegistration> registrations, CancellationToken cancellationToken);
}

/// <summary>What a record names outside its files.</summary>
internal static class OutsideChanges
{
    /// <summary>
    /// Whether <paramref name="record"/> names any change outside its files, its own or one it still releases: a record that
    /// does is not deleted while it does.
    /// </summary>
    public static bool Carries(InstallRecord record) => Count(record) > 0;

    /// <summary>Whether <paramref name="after"/> names fewer changes outside its files than <paramref name="before"/>: some were undone, and the record is saved for them.</summary>
    public static bool Undid(InstallRecord before, InstallRecord after) => Count(after) < Count(before);

    /// <summary>How many registrations, graphics preferences and config edits <paramref name="release"/> holds; none when null.</summary>
    public static int Count(SharedRelease? release) =>
        release is null ? 0 : release.Registrations.Count + release.GraphicsPreferences.Count + release.ConfigEdits.Count;

    private static int Count(InstallRecord record) =>
        record.ConfigEdits.Count + record.Registrations.Count + record.GraphicsPreferences.Count + Count(record.Releasing);
}

/// <summary>
/// The one undo of what a record changed outside its files, the rollback's, the uninstall's and the commit's release alike:
/// config edits first, through <see cref="ConfigEditUndo"/>, then graphics preferences and registrations, through
/// <see cref="IOutsideChanges"/>. What could not be undone is given back, and stays on the record.
/// </summary>
/// <param name="configs">Puts back the config edits.</param>
/// <param name="outside">Undoes the graphics preferences and registrations.</param>
internal sealed class OutsideUndo(ConfigEditUndo configs, IOutsideChanges outside)
{
    /// <summary>The undo over <paramref name="paths"/>' game folder, its config files rewritten through <paramref name="disk"/>.</summary>
    public OutsideUndo(InstallDisk disk, InstallPaths paths, IOutsideChanges outside)
        : this(new ConfigEditUndo(disk, paths), outside)
    {
    }

    /// <summary>
    /// <paramref name="record"/> with only what could not be undone: its config edits and those it still releases first, then the
    /// graphics preferences and registrations it still releases of the install it replaced, then its own.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="between">What runs after the config edits and before the rest: uninstall's steps between the two (install.md, "Uninstall from the record").</param>
    /// <param name="restored">Told each graphics preference put back, its own or one it still releases: the uninstall says them.</param>
    public async Task<InstallRecord> RecordAsync(InstallRecord record, Func<Task>? between = null, Action<GraphicsPreferenceEdit>? restored = null)
    {
        record = await configs.UndoneAsync(record);
        if (between is not null)
        {
            await between();
        }

        return record with
        {
            Releasing = record.Releasing is { } releasing ? await SystemAsync(releasing, restored) : null,
            GraphicsPreferences = await outside.UndoGraphicsPreferencesAsync(record.GraphicsPreferences, restored, CancellationToken.None),
            Registrations = await outside.UndoRegistrationsAsync(record.Registrations, CancellationToken.None),
        };
    }

    /// <summary>
    /// Undoes <paramref name="release"/>: its config edits first, then its graphics preferences, then its registrations, telling
    /// <paramref name="restored"/> each graphics preference put back.
    /// </summary>
    /// <returns>What could not be undone; null when nothing.</returns>
    public async Task<SharedRelease?> ReleaseAsync(SharedRelease release, Action<GraphicsPreferenceEdit>? restored = null) =>
        await SystemAsync(release with { ConfigEdits = await configs.UndoAsync(release.ConfigEdits) }, restored);

    // The graphics preferences, then the registrations; the config edits stay as they are.
    private async Task<SharedRelease?> SystemAsync(SharedRelease release, Action<GraphicsPreferenceEdit>? restored)
    {
        IReadOnlyList<GraphicsPreferenceEdit> preferences = await outside.UndoGraphicsPreferencesAsync(release.GraphicsPreferences, restored, CancellationToken.None);
        IReadOnlyList<LayerRegistration> registrations = await outside.UndoRegistrationsAsync(release.Registrations, CancellationToken.None);
        return registrations.Count + preferences.Count + release.ConfigEdits.Count > 0 ? new(registrations, preferences) { ConfigEdits = release.ConfigEdits } : null;
    }
}
