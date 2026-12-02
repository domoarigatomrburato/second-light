using System.CommandLine;

namespace SecondLight.Cli;

/// <summary>The rules between options the parser checks.</summary>
internal static class CliRules
{
    /// <summary>
    /// Takes the parser's own <c>--version</c> out of <paramref name="root"/>: the usage text is the parser's own help, and
    /// <c>--version</c> is the tool's own, answered alone as <c>--help</c> is.
    /// </summary>
    public static void WithoutParserVersion(RootCommand root) => _ = root.Options.Remove(root.Options.OfType<VersionOption>().Single());

    /// <summary>A usage error for each two of <paramref name="options"/> given together.</summary>
    public static void Exclusive(RootCommand root, params IReadOnlyList<Option<bool>> options)
    {
        for (int first = 0; first < options.Count; first++)
        {
            for (int second = first + 1; second < options.Count; second++)
            {
                (Option<bool> one, Option<bool> other) = (options[first], options[second]);
                root.Validators.Add(result =>
                {
                    if (result.GetResult(one) is not null && result.GetResult(other) is not null)
                    {
                        result.AddError($"{one.Name} and {other.Name} cannot be used together");
                    }
                });
            }
        }
    }
}
