using Microsoft.Extensions.Logging;
using SecondLight.Core.Records;

namespace SecondLight.Core.Install;

/// <summary>One install's resolution and application, and on any failure its rollback and its note.</summary>
/// <param name="newDisk">Makes a disk for the changes.</param>
/// <param name="outside">Undoes the changes outside the files, as a rollback and a commit's release do.</param>
/// <param name="logger">Where the run is logged.</param>
/// <param name="failures">Keeps the note.</param>
/// <param name="places">The registry and the layer folder a plan's shared steps are resolved against; null when the transaction has none.</param>
internal sealed class InstallRun(Func<InstallDisk> newDisk, IOutsideWork outside, ILogger logger, Failures failures, SharedPlaces? places = null)
{
    /// <summary>
    /// Applies <paramref name="plan"/> over <paramref name="recorded"/>, as <paramref name="resolved"/> made it concrete over that
    /// record, or resolved here when null; on a failure, rolls back and keeps the note. A backup a layer's taking back would put
    /// back that is not the file recorded refuses it, nothing written.
    /// </summary>
    /// <exception cref="InstallCancelledException">The token was cancelled: rolled back, and the note kept.</exception>
    public async Task<InstallOutcome> RunAsync(InstallPlan plan, RecordedInstall? recorded, ResolvedInstall? resolved, IProgress<InstallProgress>? progress, CancellationToken cancellationToken)
    {
        TransactionApply apply = NewApply();
        try
        {
            resolved ??= await Resolver().ResolveAsync(plan, recorded, cancellationToken);
            return await apply.RunAsync(resolved, progress, cancellationToken);
        }
        catch (OperationCanceledException cancelled)
        {
            throw new InstallCancelledException(await FailAfterAsync(cancelled, apply, plan), cancelled);
        }
        catch (BackupChangedException changed)
        {
            // Found while resolving, before the journal: nothing was written.
            return new InstallRefused(InstallRefusal.BackupChanged) { Path = changed.EntryPath };
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            return await FailAfterAsync(failure, apply, plan);
        }
    }

    private TransactionApply NewApply()
    {
        InstallDisk disk = newDisk();
        return new(disk, failures.Subject.InstallFolder, logger, outside.For(disk, failures.Subject.InstallFolder), failures);
    }

    private InstallResolver Resolver() => new(logger) { Shared = places };

    // The install failed: what its journal names is rolled back, and the reason kept; a layer's taking back's as an uninstall's.
    private async Task<InstallFailed> FailAfterAsync(Exception failure, TransactionApply apply, InstallPlan plan)
    {
        FailureOutcome outcome = FailureOutcome.NothingWritten;
        if (apply.Saved is { } journal)
        {
            InstallDisk disk = newDisk();
            RollbackStop? stop = await Rollbacks.TryRunAsync(disk, outside.For(disk, failures.Subject.InstallFolder), logger, journal, failures.Subject.GameFolder, failures.Subject.InstallFolder);
            outcome = stop is not null ? FailureOutcome.RollbackIncomplete
                : apply.Changed ? FailureOutcome.RolledBack
                : FailureOutcome.NothingWritten;
        }

        return plan.Kind.Failed(failures, failure, outcome);
    }
}
