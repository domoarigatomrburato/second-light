using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using SecondLight.Core.Diagnosis;
using SecondLight.Core.Resources;

namespace SecondLight.Core.Tests.Diagnosis;

/// <summary>
/// The rules a catalogue's ids and texts keep: ids as lowercase dotted words, texts as sentences with placeholders numbered
/// from 0, and a <c>.named</c> variant only beside a text of its own, naming one value more.
/// </summary>
internal static partial class CatalogueTexts
{
    /// <summary>The suffix of a text's variant that names one more thing (a likely executable).</summary>
    public const string Named = ".named";

    private static readonly ResourceManager _strings = new("SecondLight.Core.Resources.Strings", typeof(VerdictCatalogue).Assembly);

    public static bool IsWellFormedId(string id) => WellFormedId().IsMatch(id);

    /// <summary>The ids are unique, and each is lowercase words joined by '-' in parts joined by '.'.</summary>
    public static void AssertIds(IEnumerable<string> ids)
    {
        string[] all = [.. ids];
        Assert.HasCount(all.Length, all.Distinct(StringComparer.Ordinal), "an id is listed twice");
        foreach (string id in all)
        {
            Assert.IsTrue(IsWellFormedId(id), $"{id} is not lowercase words joined by '-' in parts joined by '.'");
        }
    }

    /// <summary>
    /// Every text id exists and is a sentence numbered from 0; the resources under <paramref name="prefix"/> are exactly those
    /// texts and their <c>.named</c> variants, each naming one value more than its text.
    /// </summary>
    public static void AssertTextsMatch(IEnumerable<string> textIds, string prefix)
    {
        string[] texts = [.. textIds];
        string[] resources = [.. _strings.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!
            .Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Where(key => key.StartsWith(prefix, StringComparison.Ordinal))];

        foreach (string textId in texts)
        {
            AssertSentence(textId);
        }

        foreach (string named in resources.Where(key => key.EndsWith(Named, StringComparison.Ordinal)))
        {
            string text = named[..^Named.Length];
            CollectionAssert.Contains(texts, text, $"{named} is a variant of no text");
            Assert.AreEqual(AssertSentence(text) + 1, AssertSentence(named), $"{named} names one value more than {text}");
        }

        CollectionAssert.AreEquivalent(texts, resources.Where(key => !key.EndsWith(Named, StringComparison.Ordinal)).ToArray(), $"a {prefix}* text with no kind, or a kind with no text");
    }

    // The text under textId exists, is a sentence, and numbers its placeholders from 0 with no gap; the count it takes.
    private static int AssertSentence(string textId)
    {
        string text = Texts.Text(textId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(text), textId);
        Assert.IsTrue(char.IsUpper(text[0]) || text[0] == '{', $"{textId} starts in sentence case");
        Assert.AreEqual('.', text[^1], $"{textId} ends as a sentence");

        int[] numbers = [.. Placeholder().Matches(text).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).Distinct().Order()];
        CollectionAssert.AreEqual(Enumerable.Range(0, numbers.Length).ToArray(), numbers, $"{textId} numbers its placeholders from 0 with no gap");
        return numbers.Length;
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)*$")]
    private static partial Regex WellFormedId();

    [GeneratedRegex(@"\{(\d+)[^}]*\}")]
    private static partial Regex Placeholder();
}
