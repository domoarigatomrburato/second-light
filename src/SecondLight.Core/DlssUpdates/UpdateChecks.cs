using SecondLight.Core.Install;
using SecondLight.Core.Records;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The checks just before the update's transaction, over the plan as it will run (install.md, "Refusal checks"): nothing started
/// from the game meanwhile, the plan fits the record, no file it changes is held, and the drive has the room for the new files
/// beside the backups. Writes nothing.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateChecks(DlssJobParts parts)
{
    /// <summary>The first check that refuses <paramref name="plan"/>; null when it can run.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<DlssRefusal?> CheckAsync(string gameFolder, string installFolder, InstallPlan plan, CancellationToken cancellationToken)
    {
        if (parts.Running(gameFolder, installFolder, "DlssUpdateRunning") is { } running)
        {
            return running;
        }

        RecordedInstall? recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        return InstallChecks.RefusalOf(plan, recorded, parts.Shared) is { } refused
            ? DlssJobParts.Refused(refused)
            : await ResolvedAsync(plan, recorded, cancellationToken);
    }

    // The plan made concrete: a file it must read and cannot, a file held, too little room.
    private async Task<DlssRefusal?> ResolvedAsync(InstallPlan plan, RecordedInstall? recorded, CancellationToken cancellationToken)
    {
        InstallPaths paths = new(plan.GameFolder);
        ResolvedInstall resolved;
        try
        {
            resolved = await new InstallResolver(parts.Logger) { Shared = parts.Shared }.ResolveAsync(plan, paths, PriorInstall.Of(recorded, paths, parts.Logger), cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return new(DlssRefusalKind.ReadOnly, FolderRefusals.Unreadable(failure).Text);
        }

        return FolderRefusals.Locked(resolved).FirstOrDefault() is { } held ? new(DlssRefusalKind.Held, held.Text)
            : FolderRefusals.FreeSpace(parts.Space, resolved).FirstOrDefault() is { } space ? new(DlssRefusalKind.Space, space.Text)
            : null;
    }
}
