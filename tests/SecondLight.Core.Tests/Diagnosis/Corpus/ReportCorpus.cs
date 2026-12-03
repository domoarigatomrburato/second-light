namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// The report corpus (diagnosis.md, "Fixtures"): the bug reports people posted, under <c>Reports/&lt;issue&gt;.md</c> as
/// posted apart from the redaction, and one case per report under <c>Cases/&lt;issue&gt;.json</c>.
/// </summary>
internal static class ReportCorpus
{
    /// <summary>The corpus folder, in the test output.</summary>
    public static string Root => Path.Join(AppContext.BaseDirectory, "Diagnosis", "Corpus");

    /// <summary>Every report's name (its issue number as the file is named, such as <c>063</c>), one data row each.</summary>
    public static IEnumerable<object[]> Reports() => Names("Reports", "*.md").Select(name => new object[] { name });

    /// <summary>Every case's name, one data row each.</summary>
    public static IEnumerable<object[]> Cases() => Names("Cases", "*.json").Select(name => new object[] { name });

    /// <summary>The report named <paramref name="name"/>, as checked in.</summary>
    public static string Report(string name) => File.ReadAllText(Path.Join(Root, "Reports", name + ".md"));

    /// <summary>The case named <paramref name="name"/>'s text.</summary>
    public static string CaseText(string name) => File.ReadAllText(Path.Join(Root, "Cases", name + ".json"));

    private static IEnumerable<string> Names(string folder, string pattern) =>
        Directory.GetFiles(Path.Join(Root, folder), pattern).Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal);
}
