using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The corpus cases' log excerpts (<c>inputs.logs.&lt;log&gt;.text</c>), by case and log, and the cases with each log as test data.</summary>
internal static class EvidenceLogs
{
    /// <summary>Every case with a ReShade log.</summary>
    public static IEnumerable<object[]> Reshade => With("reshade");

    /// <summary>Every case with a feed log.</summary>
    public static IEnumerable<object[]> Feed => With("feed");

    /// <summary>Every case with a helper log.</summary>
    public static IEnumerable<object[]> Host => With("host");

    /// <summary>Every case with a bridge log.</summary>
    public static IEnumerable<object[]> Bridge => With("bridge");

    /// <summary>Every case with an OptiScaler log.</summary>
    public static IEnumerable<object[]> Opti => With("opti");

    /// <summary>Every case with a standalone add-on log.</summary>
    public static IEnumerable<object[]> Standalone => With("standalone");

    /// <summary>Every case with a Remix log.</summary>
    public static IEnumerable<object[]> Remix => With("remix");

    /// <summary>The <paramref name="log"/> excerpt (<c>reshade</c>, <c>feed</c>, <c>host</c>, <c>bridge</c>...) of case <paramref name="id"/>, which the test knows is there.</summary>
    public static string Text(string id, string log) => Of(id, log) ?? throw new InvalidOperationException($"case {id} has no {log} log");

    /// <summary>Whether case <paramref name="id"/> holds a <paramref name="log"/> excerpt.</summary>
    public static bool Has(string id, string log) => Of(id, log) is not null;

    private static string? Of(string id, string log) => ReportCorpus.Case(id).Inputs["logs"]?[log]?["text"]?.GetValue<string>();

    private static IEnumerable<object[]> With(string log) => ReportCorpus.CaseNames.Where(id => Of(id, log) is not null).Select(id => new object[] { id });
}
