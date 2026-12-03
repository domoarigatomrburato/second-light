using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Diagnosis;

/// <summary>A catalogue's text filled in, refused when the values do not match the placeholders the template numbers.</summary>
internal static partial class CatalogueText
{
    // Every translation of a text numbers the same placeholders, so the count is read once per text id.
    private static readonly ConcurrentDictionary<string, int> _placeholders = new(StringComparer.Ordinal);

    /// <summary>The text under <paramref name="textId"/> with <paramref name="values"/> in its placeholders.</summary>
    /// <exception cref="ArgumentException">The template numbers another count of placeholders.</exception>
    public static string Format(string textId, object?[] values)
    {
        Check(textId, values);
        return Texts.Format(textId, values);
    }

    /// <exception cref="ArgumentException">The template numbers another count of placeholders.</exception>
    public static void Check(string textId, object?[] values)
    {
        int placeholders = _placeholders.GetOrAdd(textId, Count);
        if (values.Length != placeholders)
        {
            throw new ArgumentException($"{textId} takes {placeholders} values, not {values.Length}", nameof(values));
        }
    }

    private static int Count(string textId) =>
        Placeholder().Matches(Texts.Text(textId)).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1).DefaultIfEmpty(0).Max();

    [GeneratedRegex(@"\{(\d+)")]
    private static partial Regex Placeholder();
}
