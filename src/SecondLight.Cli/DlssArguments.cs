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
    /// The refusals an option updates anyway, anti-cheat first: each row names its option, which the parser builds, the hint a
    /// refusal of its kind prints and the note when it is given with another action say.
    /// </summary>
    public static readonly IReadOnlyList<AnywayRow> AnywayRows =
    [
        new(DlssRefusalKind.AntiCheat, "--anticheat-anyway", "with --dlss-update, update a game that ships an anti-cheat", request => request.AntiCheatAnyway),
        new(DlssRefusalKind.Kept, "--kept-anyway", "with --dlss-update, update a game marked \"keep its own\"", request => request.KeptAnyway),
    ];

    /// <summary>The options of <see cref="AnywayRows"/>, in its order.</summary>
    public IReadOnlyList<Option<bool>> Anyway { get; } =
        [.. AnywayRows.Select(row => new Option<bool>(row.Name) { Arity = ArgumentArity.Zero, Description = row.Description })];

    /// <summary>Whether the option allowing <paramref name="kind"/> was given.</summary>
    public static bool Allows(ParseResult result, DlssRefusalKind kind) =>
        result.GetValue<bool>(AnywayRows.Single(row => row.Kind == kind).Name);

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
/// <param name="Kind">The refusal it allows.</param>
/// <param name="Name">The option's name.</param>
/// <param name="Description">The option's help.</param>
/// <param name="Given">Whether a request was given the option.</param>
internal sealed record AnywayRow(DlssRefusalKind Kind, string Name, string Description, Func<CliRequest, bool> Given);
