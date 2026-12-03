using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Platform;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The guards an update by hand and update all share (dlss-updates.md, "Update, one game", step 1, and "Update all"): a known,
/// 64-bit architecture, nothing running from the game's folders, no anti-cheat unless allowed (a folder that cannot be read
/// counting as one), and not marked "keep its own" unless allowed, the anti-cheat said first when both apply.
/// </summary>
internal static class UpdateEligibility
{
    /// <summary>
    /// The first guard that refuses <paramref name="request"/>'s game in <paramref name="gameFolder"/>, against what
    /// <paramref name="processes"/> lists and the games <paramref name="held"/>; null when none does.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled during the anti-cheat scan.</exception>
    public static DlssRefusal? Refusal(DlssUpdateRequest request, string gameFolder, IProcesses processes, IReadOnlySet<GameIdentity> held, CancellationToken cancellationToken)
    {
        if (request.Game.Bitness is null)
        {
            return new(DlssRefusalKind.ArchitectureUnknown, Texts.Text(request.Game.Executable is null ? "GameUnsupportedNoExecutable" : "GameUnsupportedNoBitness"));
        }

        if (request.Game.Bitness != Bitness.Bits64)
        {
            return new(DlssRefusalKind.NotX64, Texts.Text("DlssUpdateNot64"));
        }

        string installFolder = request.Game.RecordFolder;
        return (FolderRefusals.GameRunning(processes, gameFolder, installFolder, "DlssUpdateRunning") is { } running ? new DlssRefusal(DlssRefusalKind.Running, running.Text) : null)
            ?? (request.AllowAntiCheat ? null : AntiCheat(AntiCheatScan.Run(installFolder, gameFolder, cancellationToken)))
            ?? (request.AllowKept || !held.Contains(GameIdentity.Of(request.Game.Folder)) ? null : new(DlssRefusalKind.Kept, Texts.Format("DlssUpdateKept", request.Game.Name)));
    }

    // A folder the scan could not read counts as an anti-cheat present.
    private static DlssRefusal? AntiCheat(AntiCheatFinding finding) => finding.Verdict switch
    {
        AntiCheatVerdict.Present => new(DlssRefusalKind.AntiCheat, Texts.Format("DlssUpdateAntiCheat", string.Join(", ", finding.Products))),
        AntiCheatVerdict.Unknown => new(DlssRefusalKind.AntiCheat, Texts.Text("DlssUpdateAntiCheatUnknown")),
        _ => null,
    };
}
