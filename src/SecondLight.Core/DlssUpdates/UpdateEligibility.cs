using SecondLight.Core.Executables;
using SecondLight.Core.Library;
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
    /// Every guard, in the order an update by hand says them; update all walks the same list, so a guard added here reaches
    /// both.
    /// </summary>
    public static IReadOnlyList<UpdateGuard> Guards { get; } =
    [
        new(null, Cheap: true, subject => Architecture(subject.Game)),
        new(null, Cheap: true, subject => DlssRefusals.Running(subject.Game, subject.Processes, JobWording.Update)),
        new(DlssRefusalKind.AntiCheat, Cheap: false, subject => AntiCheat(subject.Game, subject.Cancellation)),
        new(DlssRefusalKind.Kept, Cheap: true, subject => Kept(subject.Game, subject.Held())),
    ];

    /// <summary>An update by hand: the first of <paramref name="guards"/> that refuses, a kind <paramref name="allowed"/> skipped; null when none does.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled during the anti-cheat scan.</exception>
    public static DlssRefusal? Refusal(IReadOnlyList<UpdateGuard> guards, IReadOnlySet<DlssRefusalKind> allowed, GuardSubject subject)
    {
        foreach (UpdateGuard guard in guards)
        {
            if ((guard.Kind is not { } kind || !allowed.Contains(kind)) && guard.Check(subject) is { } refusal)
            {
                return refusal;
            }
        }

        return null;
    }

    /// <summary>
    /// Update all: none of <paramref name="guards"/> refuses, with nothing allowed, and <paramref name="behind"/> holds. The cheap
    /// guards go first, then <paramref name="behind"/>, then the costly ones, so only a game behind is scanned for an anti-cheat.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled during the anti-cheat scan.</exception>
    public static async Task<bool> PassesAsync(IReadOnlyList<UpdateGuard> guards, GuardSubject subject, Func<Task<bool>> behind) =>
        guards.All(guard => !guard.Cheap || guard.Check(subject) is null)
        && await behind()
        && guards.All(guard => guard.Cheap || guard.Check(subject) is null);

    /// <summary>The game not known to be 64-bit; null when it is.</summary>
    public static DlssRefusal? Architecture(GameEntry game) => game.Bitness switch
    {
        null => new(DlssRefusalKind.ArchitectureUnknown, Texts.Text(game.Executable is null ? "GameUnsupportedNoExecutable" : "GameUnsupportedNoBitness")),
        not Bitness.Bits64 => new(DlssRefusalKind.NotX64, Texts.Text("DlssUpdateNot64")),
        _ => null,
    };

    /// <summary>An anti-cheat installed with the game, a folder the scan could not read counting as one; null when there is none.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled during the scan.</exception>
    public static DlssRefusal? AntiCheat(GameEntry game, CancellationToken cancellationToken)
    {
        AntiCheatFinding finding = AntiCheatScan.Run(game.RecordFolder, game.FullFolder, cancellationToken);
        return finding.Verdict switch
        {
            AntiCheatVerdict.Present => new(DlssRefusalKind.AntiCheat, Texts.Format("DlssUpdateAntiCheat", string.Join(", ", finding.Products))),
            AntiCheatVerdict.Unknown => new(DlssRefusalKind.AntiCheat, Texts.Text("DlssUpdateAntiCheatUnknown")),
            _ => null,
        };
    }

    /// <summary>The game among the games <paramref name="held"/>; null when it is not.</summary>
    public static DlssRefusal? Kept(GameEntry game, IReadOnlySet<GameIdentity> held) =>
        KeptGames.IsKept(held, game) ? new(DlssRefusalKind.Kept, Texts.Format("DlssUpdateKept", game.Name)) : null;
}

/// <summary>One guard: the kind a caller may allow, which skips it (null when none may), and whether it runs without walking the game's folders.</summary>
internal sealed record UpdateGuard(DlssRefusalKind? Kind, bool Cheap, Func<GuardSubject, DlssRefusal?> Check);

/// <summary>What the guards read of one game; the games kept are read only when the guard that needs them runs.</summary>
internal readonly record struct GuardSubject(GameEntry Game, IProcesses Processes, Func<IReadOnlySet<GameIdentity>> Held, CancellationToken Cancellation);

/// <summary>
/// The key "keep its own" marks a game under in the person's settings: its game folder's identity, on purpose not its install
/// folder's (the record's), so the mark is the game's wherever the tool writes into it.
/// </summary>
internal static class KeptGames
{
    public static GameIdentity Key(GameEntry game) => GameIdentity.Of(game.Folder);

    /// <summary>Whether <paramref name="game"/> is among the games <paramref name="held"/>; its key, which resolves links on disk, read only when some are.</summary>
    public static bool IsKept(IReadOnlySet<GameIdentity> held, GameEntry game) => held.Count > 0 && held.Contains(Key(game));
}
