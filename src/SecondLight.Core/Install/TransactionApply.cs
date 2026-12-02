using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Install;

/// <summary>
/// The journal, the groups, the check and the commit of one install, as resolved. Before each group every
/// path it touches is on the saved record; after it, its entries are settled and the record saved again.
/// </summary>
/// <param name="disk">Makes the changes.</param>
/// <param name="installFolder">Where the record is.</param>
/// <param name="logger">Where vanished files and the commit's tail are logged.</param>
/// <param name="outside">Releases at commit what the previous install relied on outside the game folder and this one does not.</param>
internal sealed partial class TransactionApply(InstallDisk disk, string installFolder, ILogger logger, IOutsideChanges outside)
{
    private const int LoggedVanished = 8;
    private const int NamedVanished = 4;

    /// <summary>The record last saved: what a rollback starts from; null while none was.</summary>
    public InstallRecord? Saved { get; private set; }

    /// <summary>Whether any change other than a record save went ahead.</summary>
    public bool Changed => disk.Changed;

    /// <summary>Applies <paramref name="resolved"/> and commits it.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled before the commit.</exception>
    public async Task<InstallCommitted> RunAsync(ResolvedInstall resolved, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        int step = 0;
        void Next(string name) => progress?.Report(new(++step, resolved.ProgressSteps, name));

        Next(Texts.Text("InstallStepJournal"));
        InstallRecord record = resolved.Opening;
        await SaveAsync(record, cancellationToken);
        foreach (ResolvedGroup group in resolved.Groups)
        {
            Next(group.Name);
            record = await GroupAsync(resolved.Paths, group, record, cancellationToken);
        }

        Next(Texts.Text("InstallStepVerify"));
        IReadOnlyList<string> vanished = await VanishedAsync(resolved, cancellationToken);
        Next(Texts.Text("InstallStepCommit"));
        cancellationToken.ThrowIfCancellationRequested();
        return await CommitAsync(resolved, record, vanished, cancellationToken);
    }

    // Committed, saved, and its tail finished.
    private async Task<InstallCommitted> CommitAsync(ResolvedInstall resolved, InstallRecord record, IReadOnlyList<string> vanished, CancellationToken cancellationToken)
    {
        string[] quarantined = vanished.Count == 0 ? [] : [Quarantined(vanished)];
        record = resolved.Committed(Committed(record, resolved.Paths), quarantined);
        await SaveAsync(record, cancellationToken);
        List<GraphicsPreferenceEdit> restored = [];
        await FinishCommitAsync(record, resolved.Paths, restored);
        return resolved.Outcome(record, quarantined, restored);
    }

    // The previous install's config edits, as the record's game folder names them, merged or released at the commit.
    private InstallRecord Committed(InstallRecord record, InstallPaths paths) =>
        Releases.Committed(record, PriorInstall.Before(record, installFolder, paths, logger));

    private async Task<InstallRecord> GroupAsync(InstallPaths paths, ResolvedGroup group, InstallRecord record, CancellationToken cancellationToken)
    {
        if (group.Actions.Count == 0)
        {
            return record;
        }

        cancellationToken.ThrowIfCancellationRequested();
        record = group.JournaledOnto(record);
        await SaveAsync(record, cancellationToken);
        foreach (InstallAction action in group.Actions)
        {
            record = await ActionAsync(paths, action, record, cancellationToken);
        }

        record = record with { Entries = [.. record.Entries.Select(Settled)] };
        await SaveAsync(record, cancellationToken);
        return record;
    }

    // An action's changes, in order; a failure the action tolerates ends them and is accounted for on the record.
    private async Task<InstallRecord> ActionAsync(InstallPaths paths, InstallAction action, InstallRecord record, CancellationToken cancellationToken)
    {
        InstallRecord? tolerated = null;
        try
        {
            foreach (DiskChange change in action.Changes(paths))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await disk.RunAsync(change, cancellationToken);
            }
        }
        catch (Exception failure) when (failure is not OperationCanceledException && (tolerated = action.Tolerate(record, failure)) is not null)
        {
            LogTolerated(logger, failure, action.Path);
        }

        return tolerated ?? record;
    }

    // A pending entry, once its group ran, is written, or moved aside when nothing was written at it.
    private static RecordEntry Settled(RecordEntry entry) =>
        entry.State != EntryState.Pending ? entry
        : entry with { State = entry.Written is null ? EntryState.MovedAside : EntryState.Written };

    private async Task SaveAsync(InstallRecord record, CancellationToken cancellationToken)
    {
        await disk.SaveRecordAsync(installFolder, record, cancellationToken);
        Saved = record;
    }

    // The component files this run wrote, not there with the size and hash written: antivirus, almost always.
    private async Task<IReadOnlyList<string>> VanishedAsync(ResolvedInstall resolved, CancellationToken cancellationToken)
    {
        List<string> vanished = [];
        foreach (RecordEntry entry in resolved.Journaled.Where(entry => entry is { Class: EntryClass.Component, State: EntryState.Pending, Written: not null }))
        {
            if (!await entry.Written!.IsAtAsync(resolved.Paths.Full(entry.Path), cancellationToken))
            {
                vanished.Add(entry.Path);
            }
        }

        foreach (string path in vanished.Take(LoggedVanished))
        {
            LogVanished(logger, path);
        }

        return vanished;
    }

    private static string Quarantined(IReadOnlyList<string> vanished) =>
        Texts.Format("InstallQuarantined", vanished.Count, string.Join(", ", vanished.Take(NamedVanished)) + (vanished.Count > NamedVanished ? "..." : ""));

    // Committed: what the previous install relied on outside the folder is released (each graphics preference put back told to
    // restored), the held files go, and the record is saved without them, or deleted when nothing is left on it. Nothing here fails the install: what is left, the next transaction on the folder finishes first.
    private async Task FinishCommitAsync(InstallRecord record, InstallPaths paths, List<GraphicsPreferenceEdit> restored)
    {
        try
        {
            _ = await HeldFiles.FinishCommitAsync(record, paths, disk, installFolder, outside, logger, restored);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            LogCommitTail(logger, failure, installFolder);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} could not be set; the install goes on without it")]
    private static partial void LogTolerated(ILogger logger, Exception failure, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} was written and is no longer there as written")]
    private static partial void LogVanished(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The install in {Folder} committed, but deleting its held files stopped; the next install of the folder finishes it")]
    private static partial void LogCommitTail(ILogger logger, Exception failure, string folder);
}
