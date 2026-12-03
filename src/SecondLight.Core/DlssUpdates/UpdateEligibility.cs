using SecondLight.Core.Executables;
using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Library.Protection;
using SecondLight.Core.Platform;
using SecondLight.Core.Resources;
using SecondLight.Core.State;

namespace SecondLight.Core.DlssUpdates;

/// <summary>
/// The guards an update by hand and update all share (dlss-updates.md, "Update, one game", step 1, and "Update all"): a known,
/// 64-bit architecture, nothing running from the game's folders, no anti-cheat unless allowed (a folder that cannot be read
/// counting as one), and not marked "keep its own" unless allowed, the anti-cheat said first when both apply.
/// </summary>
internal static class UpdateEligibility
{
    /// <summary>
    /// The first guard that refuses <paramref name="request"/>'s game, in the order an update by hand says them, against what
    /// <paramref name="processes"/> lists and the games <paramref name="held"/>, a program running in <paramref name="words"/>';
    /// null when none does.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled during the anti-cheat scan.</exception>
    public static DlssRefusal? Refusal(DlssUpdateRequest request, IProcesses processes, IReadOnlySet<GameIdentity> held, JobWording words, CancellationToken cancellationToken)
    {
        GameEntry game = request.Game;
        return Architecture(game)
            ?? Running(game, processes, words)
            ?? (request.AllowAntiCheat ? null : AntiCheat(game, cancellationToken))
            ?? (request.AllowKept ? null : Kept(game, KeptGames.Key(game), held));
    }

    /// <summary>The game not known to be 64-bit; null when it is.</summary>
    public static DlssRefusal? Architecture(GameEntry game) => game.Bitness switch
    {
        null => new(DlssRefusalKind.ArchitectureUnknown, Texts.Text(game.Executable is null ? "GameUnsupportedNoExecutable" : "GameUnsupportedNoBitness")),
        not Bitness.Bits64 => new(DlssRefusalKind.NotX64, Texts.Text("DlssUpdateNot64")),
        _ => null,
    };

    /// <summary>A program from the game's folders that <paramref name="processes"/> lists, in <paramref name="words"/>'; null when none runs.</summary>
    public static DlssRefusal? Running(GameEntry game, IProcesses processes, JobWording words) =>
        FolderRefusals.GameRunning(processes, game.FullFolder, game.RecordFolder) is { } running ? DlssRefusals.Of(running, words) : null;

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

    /// <summary>The game, whose "keep its own" key is <paramref name="key"/>, among the games <paramref name="held"/>; null when it is not.</summary>
    public static DlssRefusal? Kept(GameEntry game, GameIdentity key, IReadOnlySet<GameIdentity> held) =>
        held.Contains(key) ? new(DlssRefusalKind.Kept, Texts.Format("DlssUpdateKept", game.Name)) : null;
}

/// <summary>
/// The key "keep its own" marks a game under in the person's settings: its game folder's identity, on purpose not its install
/// folder's (the record's), so the mark is the game's wherever the tool writes into it.
/// </summary>
internal static class KeptGames
{
    /// <summary>The key of <paramref name="game"/>'s mark.</summary>
    public static GameIdentity Key(GameEntry game) => GameIdentity.Of(game.Folder);

    /// <summary>Whether <paramref name="settings"/> mark <paramref name="game"/> "keep its own".</summary>
    public static bool IsKept(SettingsStore settings, GameEntry game) => settings.DlssHold().Contains(Key(game));

    /// <summary>Marks <paramref name="game"/> "keep its own" in <paramref name="settings"/>, or takes the mark back.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled while waiting for another writer of the settings.</exception>
    public static void Set(SettingsStore settings, GameEntry game, bool kept, CancellationToken cancellationToken) =>
        settings.SetDlssHold(Key(game), kept, cancellationToken);
}
