using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Library;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>What a test reads of an update all, and the points where it acts during one.</summary>
internal static class Passes
{
    /// <summary>Each game, as <c>name result</c>, joined by <c>|</c>.</summary>
    public static string Results(DlssUpdateAllOutcome outcome) => string.Join("|", outcome.Games.Select(game => $"{game.Game.Name} {game.Result}"));

    /// <summary>
    /// Each game as <c>name: N replaced</c>, <c>name: rolled back</c> for a refusal that says nothing was changed, or
    /// <c>name: kind</c>, joined by <c>|</c>.
    /// </summary>
    public static string Ends(DlssUpdateAllOutcome outcome) => string.Join("|", outcome.Games.Select(game => $"{game.Game.Name}: {End(game.Outcome)}"));

    /// <summary>Each game's refusal text, empty for none, joined by <c>|</c>.</summary>
    public static string Said(DlssUpdateAllOutcome outcome) => string.Join("|", outcome.Games.Select(game => game.Outcome.Refusal?.Text ?? ""));

    public static string Named(IEnumerable<GameEntry> games) => string.Join("|", games.Select(game => game.Name));

    /// <summary>The games the pass took, joined by <c>|</c>.</summary>
    public static string Taken(DlssUpdateAllOutcome outcome) => Named(outcome.Games.Select(game => game.Game));

    /// <summary>Progress that runs <paramref name="act"/> once <paramref name="game"/>'s turn has ended.</summary>
    public static PassPoint AfterTurn(string game, Action act) => new(step => step is DlssTurnEnded && step.Game.Name == game, act);

    /// <summary>Progress that runs <paramref name="act"/> at step <paramref name="number"/> of <paramref name="game"/>'s transaction.</summary>
    public static PassPoint AtStep(string game, int number, Action act) => new(step => step is DlssTurnStep { Step.Step: var at } && at == number && step.Game.Name == game, act);

    /// <summary>Progress that only remembers.</summary>
    public static PassPoint Listening() => new(_ => false, () => { });

    private static string End(DlssUpdateOutcome outcome) => outcome.Refusal switch
    {
        null => $"{outcome.Replaced.Count} replaced",
        { Text: var text } when text.Contains("Nothing was changed", StringComparison.Ordinal) => "rolled back",
        { Kind: var kind } => kind.ToString(),
    };
}

/// <summary>Progress that runs an action, once, at the first step <paramref name="at"/> picks, on the reporting thread; and remembers every step.</summary>
internal sealed class PassPoint(Func<DlssUpdateAllProgress, bool> at, Action act) : IProgress<DlssUpdateAllProgress>
{
    private readonly List<string> _said = [];
    private bool _done;

    /// <summary>Every step told of <paramref name="game"/>, each kind once, as <c>game</c>, <c>game step</c> or <c>game result</c>, joined by <c>|</c>.</summary>
    public string Told(string game) => string.Join("|", _said.Where(said => said.Split(' ')[0] == game).Distinct());

    public void Report(DlssUpdateAllProgress value)
    {
        _said.Add(value.Game.Name + value switch
        {
            DlssTurnEnded { Ended: var ended } => $" {ended.Result}",
            DlssTurnStep => " step",
            _ => "",
        });
        if (!_done && at(value))
        {
            _done = true;
            act();
        }
    }
}
