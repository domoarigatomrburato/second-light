using System.CommandLine;

namespace SecondLight.Cli;

/// <summary>The rules between options the parser checks.</summary>
internal static class CliRules
{
    /// <summary>The usage text of <paramref name="root"/>, as <c>--help</c> prints it.</summary>
    public static string Usage(RootCommand root)
    {
        using StringWriter text = new();
        _ = root.Parse(["--help"]).Invoke(new() { Output = text });
        return text.ToString();
    }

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
