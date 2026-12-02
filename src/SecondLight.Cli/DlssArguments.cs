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

    public Option<bool> AntiCheatAnyway { get; } = new("--anticheat-anyway") { Arity = ArgumentArity.Zero, Description = "with --dlss-update, update a game that ships an anti-cheat" };

    /// <summary>The DLSS action asked; null for none.</summary>
    public CliAction? ActionOf(ParseResult result) =>
        result.GetValue(Update) ? CliAction.DlssUpdate : result.GetValue(Restore) ? CliAction.DlssRestore : null;

    /// <summary>The families asked, each once; empty for every family, the same empty list as a request's default.</summary>
    public IReadOnlyList<RuntimeFamily> Families(ParseResult result) => result.GetValue(Family) is { Length: > 0 } families ? [.. families.Distinct()] : [];

    /// <summary>
    /// Adds the options to <paramref name="root"/> before <paramref name="before"/>, the two actions exclusive with each other and
    /// with <paramref name="actions"/>, and a usage error for each of <paramref name="installOptions"/> given with either.
    /// </summary>
    public void AddTo(RootCommand root, Option before, Option<bool>[] actions, Option[] installOptions)
    {
        int at = root.Options.IndexOf(before);
        foreach (Option option in new Option[] { Update, Restore, Family, AntiCheatAnyway }.Reverse())
        {
            root.Options.Insert(at, option);
        }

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
