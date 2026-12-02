using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>The reads and jobs a test runs on an update bed, each through a new service, and what it reads of the folder.</summary>
internal static class UpdateJobs
{
    /// <summary>The game as read now.</summary>
    public static async Task<GameEntry> GameAsync(this UpdateBed bed) => (await bed.NewService().ReadFolderAsync(bed.Root, bed.Context.CancellationToken)).Entry;

    /// <summary>The game's runtimes with their states, as read now.</summary>
    public static async Task<GameRuntimeStates> ReadAsync(this UpdateBed bed) => await bed.NewService().Dlss.ReadRuntimesAsync(await bed.GameAsync(), bed.Context.CancellationToken);

    /// <summary>Updates the families asked (every one when none), as the person allows.</summary>
    public static async Task<DlssUpdateOutcome> UpdateAsync(this UpdateBed bed, bool allowAntiCheat = false, params RuntimeFamily[] families) =>
        await bed.NewService().Dlss.UpdateAsync(new(await bed.GameAsync(), families, allowAntiCheat), null, bed.Context.CancellationToken);

    /// <summary>Updates every family, telling <paramref name="progress"/> each step of the transaction.</summary>
    public static async Task<DlssUpdateOutcome> UpdateAsync(this UpdateBed bed, IProgress<InstallProgress> progress, CancellationToken cancellationToken) =>
        await bed.NewService().Dlss.UpdateAsync(new(await bed.GameAsync(), [], false), progress, cancellationToken);

    /// <summary>Updates every family through a service with this folder access or these drives.</summary>
    public static async Task<DlssUpdateOutcome> UpdateWithAsync(this UpdateBed bed, IFolderAccess? access = null, IFreeSpace? space = null) =>
        await bed.NewService(access, space).Dlss.UpdateAsync(new(await bed.GameAsync(), [], false), null, bed.Context.CancellationToken);

    /// <summary>Updates the families asked (every one when none), which the test expects to commit.</summary>
    public static async Task<DlssUpdateOutcome> UpdatedAsync(this UpdateBed bed, params RuntimeFamily[] families)
    {
        DlssUpdateOutcome outcome = await bed.UpdateAsync(families: families);
        Assert.IsNull(outcome.Refusal, outcome.Refusal?.Text);
        return outcome;
    }

    /// <summary>Restores the families asked (every one when none).</summary>
    public static async Task<DlssRestoreOutcome> RestoreAsync(this UpdateBed bed, params RuntimeFamily[] families) =>
        await bed.NewService().Dlss.RestoreAsync(await bed.GameAsync(), families, bed.Context.CancellationToken);

    /// <summary>The version stamped in the game's file at <paramref name="path"/>; null when it is gone.</summary>
    public static Task<string?> VersionAsync(this UpdateBed bed, string path) => RuntimeVersions.ReadX64Async(bed.PathOf(path), bed.Context.CancellationToken);

    /// <summary>The records of the bed's folders, as the service reads and saves them.</summary>
    public static InstallRecords Records() => new(NullLogger<InstallRecords>.Instance, TimeProvider.System);

    /// <summary>The record's entries as <c>path layer</c>, joined by <c>|</c>; empty with no record.</summary>
    public static async Task<string> LayersAsync(this UpdateBed bed)
    {
        GameEntry game = await bed.GameAsync();
        RecordedInstall? recorded = await Records().FindAsync(Path.GetFullPath(game.RecordFolder), bed.Context.CancellationToken);
        return string.Join("|", (recorded?.Record?.Entries ?? []).Select(entry => $"{entry.Path} {(entry.Layer == RecordLayer.Dlss5 ? "dlss5" : "update")}"));
    }

    /// <summary>Each file replaced, as <c>family path old -> new</c>, with whether this run backed up the game's own.</summary>
    public static string Replaced(this DlssUpdateOutcome outcome) =>
        string.Join("|", outcome.Replaced.Select(file => $"{file.Family} {file.Path} {file.OldVersion} -> {file.NewVersion}{(file.BackedUp ? " backed up" : "")}"));

    /// <summary>Each file skipped, as <c>path reason</c>.</summary>
    public static string Skipped(this DlssUpdateOutcome outcome) => string.Join("|", outcome.Skipped.Select(file => $"{file.Path} {file.Reason}"));

    /// <summary>Each entry restored, as <c>family path: report</c>.</summary>
    public static string Restored(this DlssRestoreOutcome outcome) => string.Join("|", outcome.Restored.Select(file => $"{file.Family} {file.Path}: {file.Report}"));
}
