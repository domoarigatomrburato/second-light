using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;
using SecondLight.Core.State;

namespace SecondLight.Core.Install;

/// <summary>
/// Makes the <see cref="IOutsideChanges"/> of one run: its changes made through that run's disk, so the write steps, a crash
/// and a held file reach them, and "may this registration go?" asked of every install but the one being undone.
/// </summary>
internal interface IOutsideWork
{
    /// <summary>The undo of the changes outside the files of the install in <paramref name="installFolder"/>, made through <paramref name="disk"/>.</summary>
    IOutsideChanges For(InstallDisk disk, string installFolder);

    /// <summary>
    /// Deletes, through <paramref name="disk"/>, the shared layer files no registration needs any more and the temporary files a
    /// crashed write left; best effort, as the app does at start.
    /// </summary>
    Task CleanUpLayerFilesAsync(InstallDisk disk);
}

/// <summary>The outside work of a transaction or an uninstall.</summary>
internal static class OutsideWork
{
    /// <summary>
    /// The registrations and graphics preferences undone over <paramref name="shared"/>; with none (no registry, as on a
    /// system without one), nothing outside the game folder is undone and all of it stays on the record.
    /// </summary>
    public static IOutsideWork Of(SharedPlaces? shared, GameStateStore store, IInstallRecords records, ILogger logger) =>
        shared is null ? NoOutsideWork.Instance : new SharedWork(shared, store, records, logger);
}

/// <summary>No change outside the game folder is undone, every one staying on the record: the outside work without a registry.</summary>
internal sealed class NoOutsideWork : IOutsideWork, IOutsideChanges
{
    private NoOutsideWork()
    {
    }

    /// <summary>The one instance.</summary>
    public static NoOutsideWork Instance { get; } = new();

    public IOutsideChanges For(InstallDisk disk, string installFolder) => this;

    public Task CleanUpLayerFilesAsync(InstallDisk disk) => Task.CompletedTask;

    public Task<IReadOnlyList<GraphicsPreferenceEdit>> UndoGraphicsPreferencesAsync(IReadOnlyList<GraphicsPreferenceEdit> preferences, Action<GraphicsPreferenceEdit>? restored, CancellationToken cancellationToken) =>
        Task.FromResult(preferences);

    public Task<IReadOnlyList<LayerRegistration>> UndoRegistrationsAsync(IReadOnlyList<LayerRegistration> registrations, CancellationToken cancellationToken) =>
        Task.FromResult(registrations);
}
