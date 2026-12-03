using SecondLight.Core.Install;
using SecondLight.Core.Library;
using SecondLight.Core.Resources;

namespace SecondLight.Core.DlssUpdates;

/// <summary>How one game's turn in update all ended.</summary>
public enum DlssUpdateAllResult
{
    /// <summary>Its update committed.</summary>
    Updated,

    /// <summary>Its update was refused or failed, and the game rolled back whole.</summary>
    Failed,

    /// <summary>Everything was current by its turn: not counted.</summary>
    Nothing,
}

/// <summary>One game update all took, and how its update ended.</summary>
/// <param name="Game">The game.</param>
/// <param name="Outcome">Its update's outcome: the files replaced, or the refusal.</param>
public sealed record DlssUpdateAllGame(GameEntry Game, DlssUpdateOutcome Outcome)
{
    /// <summary>How the turn ended, as its refusal says.</summary>
    public DlssUpdateAllResult Result => Outcome.Refusal switch
    {
        null => DlssUpdateAllResult.Updated,
        { Kind: DlssRefusalKind.Nothing } => DlssUpdateAllResult.Nothing,
        _ => DlssUpdateAllResult.Failed,
    };
}

/// <summary>Where update all stands: a game's turn starting, a step of its transaction, or its end.</summary>
/// <param name="Game">The game whose turn it is.</param>
public abstract record DlssUpdateAllProgress(GameEntry Game);

/// <summary>A game's turn starts.</summary>
/// <param name="Game">The game.</param>
public sealed record DlssTurnStarted(GameEntry Game) : DlssUpdateAllProgress(Game);

/// <summary>A step of the game's transaction.</summary>
/// <param name="Game">The game.</param>
/// <param name="Step">The step.</param>
public sealed record DlssTurnStep(GameEntry Game, InstallProgress Step) : DlssUpdateAllProgress(Game);

/// <summary>A game's turn ended, told once the job lock is released.</summary>
/// <param name="Ended">The game and how its update ended.</param>
public sealed record DlssTurnEnded(DlssUpdateAllGame Ended) : DlssUpdateAllProgress(Ended.Game);

/// <summary>How update all ended: each game taken, in the order they were updated.</summary>
/// <param name="Games">Every game taken, with how its turn ended.</param>
public sealed record DlssUpdateAllOutcome(IReadOnlyList<DlssUpdateAllGame> Games)
{
    private const int NamesShown = 3;

    /// <summary>The status line's end: <c>dlss: N updated</c>, then <c>, M failed - &lt;up to three names&gt;</c> when some failed.</summary>
    public string Summary
    {
        get
        {
            int updated = Games.Count(game => game.Result == DlssUpdateAllResult.Updated);
            string[] failed = [.. Games.Where(game => game.Result == DlssUpdateAllResult.Failed).Select(game => game.Game.Name)];
            string summary = Texts.Format("DlssUpdateAllDone", updated);
            return failed.Length == 0 ? summary : summary + Texts.Format("DlssUpdateAllFailed", failed.Length, string.Join(", ", failed.Take(NamesShown)));
        }
    }
}

/// <summary>
/// Update all was cancelled: the game whose turn it was rolled back as its update does on a cancellation, and the games after it
/// were not started. An <see cref="OperationCanceledException"/> still, so a caller that only stops on a cancellation needs
/// nothing more; one that tells the person how it ended reads <see cref="Done"/>.
/// </summary>
public sealed class DlssUpdateAllCancelledException : OperationCanceledException
{
    internal DlssUpdateAllCancelledException(DlssUpdateAllOutcome done, OperationCanceledException cancelled)
        : base(cancelled.Message, cancelled, cancelled.CancellationToken) => Done = done;

    /// <summary>The games whose turn ended before the cancellation.</summary>
    public DlssUpdateAllOutcome Done { get; }
}

/// <summary>
/// Update all stopped before its next game: the job lock could not be taken (another copy of the tool running as administrator
/// holds it), or the pass failed between turns. The game in progress, if any, ended as its update does; the games after it were
/// not started. The cause is <see cref="Exception.InnerException"/>; <see cref="Done"/> lists the games whose turn had ended.
/// </summary>
public sealed class DlssUpdateAllStoppedException : Exception
{
    internal DlssUpdateAllStoppedException(DlssUpdateAllOutcome done, Exception stopped)
        : base(stopped.Message, stopped) => Done = done;

    /// <summary>The games whose turn ended before the pass stopped.</summary>
    public DlssUpdateAllOutcome Done { get; }
}
