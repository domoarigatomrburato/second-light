using System.Text.Json.Nodes;
using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The corpus cases' log excerpts, by kind (<c>inputs.logs.&lt;kind&gt;.text</c>), for the readers' corpus tests.</summary>
internal static class CorpusLogs
{
    /// <summary>Every case with an OptiScaler log.</summary>
    public static IEnumerable<object[]> Opti => With("opti");

    /// <summary>Every case with a standalone add-on log.</summary>
    public static IEnumerable<object[]> Standalone => With("standalone");

    /// <summary>Every case with a Remix log.</summary>
    public static IEnumerable<object[]> Remix => With("remix");

    /// <summary>The log of <paramref name="kind"/> in case <paramref name="id"/>.</summary>
    public static string Text(string id, string kind) => (string)LogOf(id, kind)!["text"]!;

    private static IEnumerable<object[]> With(string kind) => ReportCorpus.CaseNames.Where(id => LogOf(id, kind) is not null).Select(id => new object[] { id });

    private static JsonNode? LogOf(string id, string kind) => ReportCorpus.Case(id).Inputs["logs"]?[kind];
}
