using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Diagnosis;

/// <summary>A catalogue's text filled in, refused when the values do not match the placeholders the template numbers.</summary>
internal static partial class CatalogueText
{
    /// <summary>The text under <paramref name="textId"/> with <paramref name="values"/> in its placeholders.</summary>
    /// <exception cref="ArgumentException">The template numbers another count of placeholders.</exception>
    public static string Format(string textId, object?[] values)
    {
        int placeholders = Placeholder().Matches(Texts.Text(textId)).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1).DefaultIfEmpty(0).Max();
        return values.Length == placeholders
            ? Texts.Format(textId, values)
            : throw new ArgumentException($"{textId} takes {placeholders} values, not {values.Length}", nameof(values));
    }

    [GeneratedRegex(@"\{(\d+)")]
    private static partial Regex Placeholder();
}
