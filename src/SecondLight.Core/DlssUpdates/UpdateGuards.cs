using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Records;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The update's guards (dlss-updates.md, "Update, one game", step 1): a 64-bit game, nothing running from its folders, no
/// anti-cheat unless allowed (failing closed), and install's refusals for a write into the folder: an open record recovered
/// first, a newer or damaged one refused, the folder writable. A record whose replay is unknown is no reason to refuse.
/// </summary>
/// <param name="parts">Install's pieces over the process's seams.</param>
internal sealed class UpdateGuards(DlssJobParts parts)
{
    /// <summary>The folder's record past the guards, or the first guard that refuses.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> CheckAsync(DlssUpdateRequest request, string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        if (Guard(request, gameFolder, installFolder, cancellationToken) is { } guarded)
        {
            return (null, guarded);
        }

        (RecordedInstall? recorded, DlssRefusal? refusal) = await RecordAsync(gameFolder, installFolder, cancellationToken);
        return (recorded, refusal ?? Access(request.Game, installFolder));
    }

    // 64-bit, nothing running, no anti-cheat unless allowed.
    private DlssRefusal? Guard(DlssUpdateRequest request, string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        if (request.Game.Bitness != Bitness.Bits64)
        {
            return new(DlssRefusalKind.NotX64, Texts.Text("DlssUpdateNot64"));
        }

        return parts.Running(gameFolder, installFolder, "DlssUpdateRunning")
            ?? (request.AllowAntiCheat ? null : AntiCheat(AntiCheatScan.Run(installFolder, gameFolder, cancellationToken)));
    }

    // A folder the scan could not read counts as an anti-cheat present.
    private static DlssRefusal? AntiCheat(AntiCheatFinding finding) => finding.Verdict switch
    {
        AntiCheatVerdict.Present => new(DlssRefusalKind.AntiCheat, Texts.Format("DlssUpdateAntiCheat", string.Join(", ", finding.Products))),
        AntiCheatVerdict.Unknown => new(DlssRefusalKind.AntiCheat, Texts.Text("DlssUpdateAntiCheatUnknown")),
        _ => null,
    };

    // The record, an open one recovered first; a damaged, newer or foreign one, or a removal left part way, refused in install's words.
    private async Task<(RecordedInstall? Recorded, DlssRefusal? Refusal)> RecordAsync(string gameFolder, string installFolder, CancellationToken cancellationToken)
    {
        RecordedInstall? recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        if (recorded?.State is InstallState.Installing or InstallState.Removing)
        {
            if (Unrecovered(await parts.Transaction(new()).RecoverAsync(gameFolder, installFolder, parts.ToolVersion, cancellationToken)) is { } stopped)
            {
                return (recorded, stopped);
            }

            recorded = await parts.Records.FindAsync(installFolder, cancellationToken);
        }

        DlssRefusal? refusal = InstallChecks.RecordRefusal(new(gameFolder), recorded) is { } refusedRecord ? DlssJobParts.Refused(refusedRecord)
            : recorded?.State == InstallState.Removing ? DlssJobParts.Refused(new(InstallRefusal.RemovalUnfinished))
            : null;
        return (recorded, refusal);
    }

    private static DlssRefusal? Unrecovered(InstallOutcome? recovery) => recovery switch
    {
        InstallFailed failed => new(DlssRefusalKind.Record, failed.Note.Text.Replace("\n\n", " ", StringComparison.Ordinal)),
        InstallRefused refused => DlssJobParts.Refused(refused),
        _ => null,
    };

    // The install folder writable, in install's words for Xbox and Game Pass folders.
    private DlssRefusal? Access(GameEntry game, string installFolder) =>
        FolderRefusals.Access(parts.Access, game, installFolder) is { } denied ? new(DlssRefusalKind.ReadOnly, denied.Text) : null;
}
