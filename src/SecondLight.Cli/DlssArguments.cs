using System.Collections.Frozen;
using System.CommandLine;
using System.CommandLine.Parsing;
using SecondLight.Core.DlssUpdates;

namespace SecondLight.Cli;

/// <summary>The options of the DLSS update's two actions (cli.md, "The DLSS update"), and the install's options they refuse.</summary>
internal sealed class DlssArguments
{
    public Option<bool> Update { get; } = new("--dlss-update") { Arity = ArgumentArity.Zero, Description = "update the game's DLSS runtimes to NVIDIA's newest" };

    public Option<bool> Restore { get; } = new("--dlss-restore") { Arity = ArgumentArity.Zero, Description = "put the game's own DLSS runtimes back" };

    /// <summary>One family per use, repeatable.</summary>
    public Option<RuntimeFamily[]> Family { get; } = new("--family")
    {
        Description = "with --dlss-update or --dlss-restore, only this runtime family: " + string.Join(", ", CliValues.Families) + "; given again, it adds another",
        HelpName = "name",
        CustomParser = CliValues.Family,
    };

    /// <summary>
    /// The refusals an option updates anyway, one per kind the update allows, anti-cheat first: each row names its option, which
    /// the parser builds, the hint a refusal of its kind prints and the note when it is given with another action say.
    /// </summary>
    public static readonly IReadOnlyList<AnywayRow> AnywayRows = [.. DlssRefusals.Allowable.Order().Select(AnywayRow.Of)];

    /// <summary>The options of <see cref="AnywayRows"/>, in its order.</summary>
    public IReadOnlyList<Option<bool>> Anyway { get; } =
        [.. AnywayRows.Select(row => new Option<bool>(row.Name) { Arity = ArgumentArity.Zero, Description = row.Description })];

    /// <summary>The refusals whose option was given.</summary>
    public static IReadOnlySet<DlssRefusalKind> Allowed(ParseResult result) =>
        AnywayRows.Where(row => result.GetValue<bool>(row.Name)).Select(row => row.Kind).ToFrozenSet();

    /// <summary>The DLSS action asked; null for none.</summary>
    public CliAction? ActionOf(ParseResult result) =>
        result.GetValue(Update) ? CliAction.DlssUpdate : result.GetValue(Restore) ? CliAction.DlssRestore : null;

    /// <summary>The families asked, each once; empty for every family, the same empty list as a request's default.</summary>
    public IReadOnlyList<RuntimeFamily> Families(ParseResult result) => result.GetValue(Family) is { Length: > 0 } families ? [.. families.Distinct()] : [];

    /// <summary>
    /// The two actions exclusive with each other and with <paramref name="actions"/>, and a usage error for each of
    /// <paramref name="installOptions"/> given with either, as rules of <paramref name="root"/>.
    /// </summary>
    public void AddRules(RootCommand root, Option<bool>[] actions, Option[] installOptions)
    {
        CliRules.Exclusive(root, [.. actions, Update, Restore]);
        root.Validators.Add(result => InstallOnly(result, installOptions));
    }

    // A usage error for each of installOptions given with either DLSS action.
    private void InstallOnly(CommandResult result, IReadOnlyList<Option> installOptions)
    {
        if (new[] { Update, Restore }.FirstOrDefault(action => result.GetResult(action) is not null) is not { } action)
        {
            return;
        }

        foreach (Option option in installOptions.Where(option => result.GetResult(option) is not null))
        {
            result.AddError($"{option.Name} applies to an install, not to {action.Name}");
        }
    }
}

/// <summary>An option that updates a game a refusal of <paramref name="Kind"/> would stop.</summary>
internal sealed record AnywayRow(DlssRefusalKind Kind, string Name, string Description)
{
    /// <summary>The row of <paramref name="kind"/>, a refusal the update allows.</summary>
    public static AnywayRow Of(DlssRefusalKind kind) => kind switch
    {
        DlssRefusalKind.AntiCheat => new(kind, "--anticheat-anyway", "with --dlss-update, update a game that ships an anti-cheat"),
        DlssRefusalKind.Kept => new(kind, "--kept-anyway", "with --dlss-update, update a game marked \"keep its own\""),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "the command line has no option to update past it"),
    };
}
