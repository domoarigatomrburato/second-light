using System.Collections.Frozen;
using System.Text.Json;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// The report corpus (diagnosis.md, "Fixtures"): the bug reports people posted, under <c>Reports/&lt;issue&gt;.md</c> as
/// posted apart from the redaction, and one case per report under <c>Cases/&lt;issue&gt;.json</c>; each read once.
/// </summary>
internal static class ReportCorpus
{
    private static readonly Lazy<FrozenDictionary<string, string>> _reports = new(() => Load("Reports", "*.md", File.ReadAllText));

    private static readonly Lazy<FrozenDictionary<string, CorpusCase>> _cases = new(() => Load("Cases", "*.json", ReadCase));

    /// <summary>The corpus folder, in the test output.</summary>
    public static string Root => Path.Join(AppContext.BaseDirectory, "Diagnosis", "Corpus");

    /// <summary>Every report's name (its issue number as the file is named, such as <c>063</c>), in order.</summary>
    public static IEnumerable<string> Names => _reports.Value.Keys.Order(StringComparer.Ordinal);

    /// <summary>Every case's name, in order.</summary>
    public static IEnumerable<string> CaseNames => _cases.Value.Keys.Order(StringComparer.Ordinal);

    /// <summary>The report named <paramref name="name"/>, as checked in.</summary>
    public static string Report(string name) => _reports.Value[name];

    /// <summary>The case named <paramref name="name"/>.</summary>
    public static CorpusCase Case(string name) => _cases.Value[name];

    private static FrozenDictionary<string, T> Load<T>(string folder, string pattern, Func<string, T> read) =>
        Directory.GetFiles(Path.Join(Root, folder), pattern).ToFrozenDictionary(path => Path.GetFileNameWithoutExtension(path), read, StringComparer.Ordinal);

    private static CorpusCase ReadCase(string path) =>
        JsonSerializer.Deserialize<CorpusCase>(File.ReadAllText(path), CaseInputs.Json) ?? throw new InvalidDataException($"case {path} is empty");
}
