using Microsoft.Extensions.Logging.Abstractions;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>The reads and jobs a test runs on an update bed, each through a new service, and what it reads of the folder.</summary>
internal static class UpdateJobs
{
    /// <summary>A bed whose game holds <paramref name="files"/>, its runtimes updated, which the test expects to commit.</summary>
    public static async Task<UpdateBed> UpdatedBedAsync(TestContext context, params TreeFile[] files)
    {
        UpdateBed bed = new(context, files);
        _ = await bed.UpdatedAsync();
        return bed;
    }

    /// <summary>The game in <paramref name="folder"/> (the bed's root when null), as read now.</summary>
    public static async Task<GameEntry> GameAsync(this UpdateBed bed, string? folder = null) =>
        await bed.NewService().ReadFolderEntryAsync(folder ?? bed.Root, bed.Context.CancellationToken);

    /// <summary>The game's runtimes with their states, as read now.</summary>
    public static async Task<GameRuntimeStates> ReadAsync(this UpdateBed bed) => await bed.NewService().Dlss.ReadRuntimesAsync(await bed.GameAsync(), bed.Context.CancellationToken);

    /// <summary>NVIDIA's newest, as a new service reads it.</summary>
    public static async Task<RuntimeStamps?> NewestAsync(this UpdateBed bed) => (await bed.NewService().Dlss.NewestRuntimesAsync(bed.Context.CancellationToken)).Newest;

    /// <summary>Updates the game as <paramref name="run"/> asks: the bed's game, every family, nothing allowed, the bed's seams, by default.</summary>
    public static async Task<DlssUpdateOutcome> UpdateAsync(this UpdateBed bed, UpdateRun? run = null)
    {
        run ??= new();
        return await bed.NewService(run.Access, run.Space).Dlss.UpdateAsync(run.Request(run.Game ?? await bed.GameAsync()), run.Progress, run.Cancellation ?? bed.Context.CancellationToken);
    }

    /// <summary>Updates the families asked (every one when none), which the test expects to commit.</summary>
    public static async Task<DlssUpdateOutcome> UpdatedAsync(this UpdateBed bed, params RuntimeFamily[] families)
    {
        DlssUpdateOutcome outcome = await bed.UpdateAsync(new() { Families = families });
        Assert.IsNull(outcome.Refusal, outcome.Refusal?.Text);
        return outcome;
    }

    /// <summary>Marks <paramref name="game"/> (the bed's game when null) "keep its own", or takes the mark back.</summary>
    public static async Task KeepAsync(this UpdateBed bed, bool kept, GameEntry? game = null) =>
        await bed.NewService().Dlss.SetKeptAsync(game ?? await bed.GameAsync(), kept, bed.Context.CancellationToken);

    /// <summary>Restores the families asked (every one when none).</summary>
    public static async Task<DlssRestoreOutcome> RestoreAsync(this UpdateBed bed, params RuntimeFamily[] families) =>
        await bed.NewService().Dlss.RestoreAsync(await bed.GameAsync(), families, bed.Context.CancellationToken);

    /// <summary><paramref name="job"/> run while nothing may be created, renamed or deleted in the folder at <paramref name="relative"/>.</summary>
    public static async Task<T> DeniedAsync<T>(this UpdateBed bed, string relative, Func<UpdateBed, Task<T>> job)
    {
        using IDisposable denied = Access.DenyChanges(bed.PathOf(relative));
        return await job(bed);
    }
}

/// <summary>What a test reads of an update bed's folder and record, and of the jobs' outcomes.</summary>
internal static class UpdateReads
{
    /// <summary>The version stamped in the game's file at <paramref name="path"/>; null when it is gone.</summary>
    public static Task<string?> VersionAsync(this UpdateBed bed, string path) => Executable.X64VersionAsync(bed.PathOf(path), bed.Context.CancellationToken);

    /// <summary>The records of the bed's folders, as the service reads and saves them.</summary>
    public static InstallRecords Records() => new(NullLogger<InstallRecords>.Instance, TimeProvider.System);

    /// <summary>The game's record saved again as <paramref name="edit"/> makes it, as another build or a crash could leave it.</summary>
    public static async Task EditRecordAsync(this UpdateBed bed, Func<InstallRecord, InstallRecord> edit)
    {
        string folder = (await bed.GameAsync()).RecordFolder;
        InstallRecord record = (await Records().FindAsync(folder, bed.Context.CancellationToken))!.Record!;
        await Records().SaveAsync(folder, edit(record), DiskSeam.Real, bed.Context.CancellationToken);
    }

    /// <summary>The record's entries as <c>path layer</c>, joined by <c>|</c>; empty with no record.</summary>
    public static async Task<string> LayersAsync(this UpdateBed bed)
    {
        RecordedInstall? recorded = await Records().FindAsync((await bed.GameAsync()).RecordFolder, bed.Context.CancellationToken);
        return string.Join("|", (recorded?.Record?.Entries ?? []).Select(TakeBacks.Layered));
    }

    /// <summary>Each file replaced, as <c>family path old -> new</c>, with whether this run backed up the game's own.</summary>
    public static string Replaced(this DlssUpdateOutcome outcome) =>
        string.Join("|", outcome.Replaced.Select(file => $"{file.Family} {file.Path} {file.OldVersion} -> {file.NewVersion}{(file.BackedUp ? " backed up" : "")}"));

    /// <summary>Each file skipped, as <c>path reason</c>.</summary>
    public static string Skipped(this DlssUpdateOutcome outcome) => string.Join("|", outcome.Skipped.Select(file => $"{file.Path} {file.Reason}"));

    /// <summary>Each entry restored, as <c>family path: report</c>.</summary>
    public static string Restored(this DlssRestoreOutcome outcome) => string.Join("|", outcome.Restored.Select(file => $"{file.Family} {file.Path}: {file.Report}"));
}

/// <summary>How a test runs an update.</summary>
internal sealed record UpdateRun
{
    /// <summary>The game updated; the bed's when null.</summary>
    public GameEntry? Game { get; init; }

    /// <summary>The refusals the person chose "update anyway" past; none by default.</summary>
    public IReadOnlyCollection<DlssRefusalKind> Allowed { get; init; } = [];

    /// <summary>The request for <paramref name="game"/>, the families and refusals allowed as asked.</summary>
    public DlssUpdateRequest Request(GameEntry game) => new(game, Families) { Allowed = Allowed.ToHashSet() };

    /// <summary>The families asked; every one when empty.</summary>
    public IReadOnlyCollection<RuntimeFamily> Families { get; init; } = [];

    /// <summary>The folder access; the bed's when null.</summary>
    public IFolderAccess? Access { get; init; }

    /// <summary>The drives; the bed's when null.</summary>
    public IFreeSpace? Space { get; init; }

    /// <summary>Where the transaction reports its steps.</summary>
    public IProgress<InstallProgress>? Progress { get; init; }

    /// <summary>The run's token; the test's when null.</summary>
    public CancellationToken? Cancellation { get; init; }
}
