using System.Collections.Frozen;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Platform;
using SecondLight.Core.Records;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The update's guards (dlss-updates.md, "Update, one game", step 1): those update all shares (<see cref="UpdateEligibility"/>),
/// against the programs running now and the games kept now, then install's refusals for a write into the folder: an open record
/// recovered first, a newer or damaged one refused, the folder writable. A record whose replay is unknown is no reason to refuse.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateGuards(DlssJobParts parts)
{
    /// <summary>The folder's record past the guards, or the first guard that refuses.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> CheckAsync(DlssUpdateRequest request, string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        if (UpdateEligibility.Refusal(request, gameFolder, parts.Processes, Held(request), cancellationToken) is { } guarded)
        {
            return (null, guarded);
        }

        (RecordedInstall? recorded, DlssRefusal? refusal) = await RecordAsync(gameFolder, installFolder, cancellationToken);
        return (recorded, refusal ?? Access(request.Game, installFolder));
    }

    // The games kept, read only when keeping one would refuse the update.
    private IReadOnlySet<GameIdentity> Held(DlssUpdateRequest request) => request.AllowKept ? FrozenSet<GameIdentity>.Empty : parts.Settings.DlssHold();

    // The record, an open one recovered first; a damaged, newer or foreign one, or a removal left part way, refused in install's words.
    private async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> RecordAsync(string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        (RecordedInstall? recorded, DlssRefusal? stopped) = await parts.FinishedRecordAsync(gameFolder, installFolder, runningTextId: null, cancellationToken);
        if (stopped is not null)
        {
            return (recorded, stopped);
        }

        DlssRefusal? refusal = InstallChecks.RecordRefusal(new(gameFolder), recorded) is { } refusedRecord ? DlssJobParts.Refused(refusedRecord)
            : recorded?.State == InstallState.Removing ? DlssJobParts.Refused(new(InstallRefusal.RemovalUnfinished))
            : null;
        return (recorded, refusal);
    }

    // The install folder writable, in install's words for Xbox and Game Pass folders.
    private DlssRefusal? Access(GameEntry game, string installFolder) =>
        parts.Refusals.Access(game, installFolder) is { } denied ? new(DlssRefusalKind.ReadOnly, denied.Text) : null;
}
