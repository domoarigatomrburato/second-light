using System.CommandLine.Parsing;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Routes;

namespace SecondLight.Cli;

/// <summary>The values the options take, as the person types them, and what they name.</summary>
internal static class CliValues
{
    /// <summary>The routes' ids (<c>native</c>, <c>optiscaler</c> ...).</summary>
    public static IEnumerable<string> Routes => Enum.GetValues<RouteId>().Select(RouteIds.Id);

    /// <summary>The OptiScaler build keys (<c>wilsjo2-mfg</c> ...).</summary>
    public static IEnumerable<string> OptiBuildKeys => Enum.GetValues<OptiScalerBuildKey>().Select(key => key.Build().Key);

    /// <summary>The stored frame generation sets' names (<c>sm86-winmm</c> ...).</summary>
    public static IEnumerable<string> OwnSets => Enum.GetValues<OwnFrameGeneration>().Select(set => set.StoreFolder());

    /// <summary>The runtime families' names as <c>--family</c> takes them, in the order of <see cref="RuntimeFamily"/>.</summary>
    public static IEnumerable<string> Families => RuntimeFamilies.All.Select(FamilyName);

    /// <summary>The families <c>--family</c> names, or its error.</summary>
    public static RuntimeFamily[] Family(ArgumentResult result)
    {
        RuntimeFamily?[] families = [.. result.Tokens.Select(token => RuntimeFamilies.All.Select(family => (RuntimeFamily?)family).FirstOrDefault(family => string.Equals(FamilyName(family!.Value), token.Value, StringComparison.OrdinalIgnoreCase)))];
        if (families.Any(family => family is null))
        {
            result.AddError("--family takes one of: " + string.Join(", ", Families));
            return [];
        }

        return [.. families.OfType<RuntimeFamily>()];
    }

    // A family's name on the command line.
    private static string FamilyName(RuntimeFamily family) => family switch
    {
        RuntimeFamily.SuperResolution => ComponentIds.Dlss,
        RuntimeFamily.FrameGeneration => ComponentIds.Dlssg,
        _ => ComponentIds.Dlssd,
    };

    /// <summary>The route <c>--route</c> names; a value that is no route's id the option's own list refuses.</summary>
    public static RouteId? Route(ArgumentResult result) => RouteIds.TryParse(result.Tokens.Single().Value, out RouteId route) ? route : null;

    /// <summary>The build <c>--opti-build</c> names, or its error.</summary>
    public static OptiScalerBuildKey? OptiBuild(ArgumentResult result)
    {
        if (SettingNames.TryParse(result.Tokens.Single().Value, out OptiScalerBuildKey build))
        {
            return build;
        }

        result.AddError("--opti-build takes one of: " + string.Join(", ", OptiBuildKeys));
        return null;
    }

    /// <summary>The stored set <c>--own-fg</c> names, or its error: no value, or one that names no set.</summary>
    public static OwnFrameGeneration? OwnSet(ArgumentResult result)
    {
        if (result.Tokens.Count == 0)
        {
            result.AddError("--own-fg takes the path of the .dll you downloaded, or a name you used before");
            return null;
        }

        if (SettingNames.TryParse(result.Tokens[0].Value, out OwnFrameGeneration set))
        {
            return set;
        }

        result.AddError($"--own-fg: taking a downloaded .dll by its path is not available yet - give the name of a stored set ({string.Join(", ", OwnSets)})");
        return null;
    }

    /// <summary>Refuses a folder starting with <c>-</c>: the parser takes an unknown option given alone for the folder.</summary>
    public static void NotAnOption(ArgumentResult result)
    {
        if (result.Tokens.SingleOrDefault()?.Value is { } value && value.StartsWith('-', StringComparison.Ordinal))
        {
            result.AddError($"Unrecognized command or argument '{value}'.");
        }
    }
}
