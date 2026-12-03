using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Tests.Diagnosis;

/// <summary>The rules a catalogue's ids and texts keep: ids as lowercase dotted words, texts as sentences with numbered placeholders.</summary>
internal static partial class CatalogueTexts
{
    public static bool IsWellFormedId(string id) => WellFormedId().IsMatch(id);

    /// <summary>The text under <paramref name="textId"/> exists, is a sentence, and numbers its placeholders from 0 with no gap.</summary>
    public static void AssertSentence(string textId)
    {
        string text = Texts.Text(textId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(text), textId);
        Assert.IsTrue(char.IsUpper(text[0]) || text[0] == '{', $"{textId} starts in sentence case");
        Assert.AreEqual('.', text[^1], $"{textId} ends as a sentence");

        int[] numbers = [.. Placeholder().Matches(text).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).Distinct().Order()];
        CollectionAssert.AreEqual(Enumerable.Range(0, numbers.Length).ToArray(), numbers, $"{textId} numbers its placeholders from 0 with no gap");
        _ = Texts.Format(textId, [.. numbers.Select(number => (object?)$"<{number}>")]);
    }

    /// <summary>Every resource id that starts with <paramref name="prefix"/>.</summary>
    public static IEnumerable<string> IdsStartingWith(string prefix)
    {
        ResourceManager strings = new("SecondLight.Core.Resources.Strings", typeof(VerdictCatalogue).Assembly);
        ResourceSet set = strings.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!;
        return set.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Where(key => key.StartsWith(prefix, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)*$")]
    private static partial Regex WellFormedId();

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex Placeholder();
}
