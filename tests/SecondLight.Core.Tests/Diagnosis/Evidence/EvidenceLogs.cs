using SecondLight.Core.Tests.Diagnosis.Corpus;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The corpus's log excerpts, by case and log, for the readers' tests.</summary>
internal static class EvidenceLogs
{
    /// <summary>The <paramref name="log"/> excerpt (<c>reshade</c>, <c>feed</c>, <c>host</c>, <c>bridge</c>...) of case <paramref name="id"/>, or null when the case has none.</summary>
    public static string? Of(string id, string log) => ReportCorpus.Case(id).Inputs["logs"]?[log]?["text"]?.GetValue<string>();

    /// <summary>The <paramref name="log"/> excerpt of case <paramref name="id"/>, which the test knows is there.</summary>
    public static string Text(string id, string log) => Of(id, log) ?? throw new InvalidOperationException($"case {id} has no {log} log");

    /// <summary>Every case's <paramref name="log"/> excerpt, by case.</summary>
    public static IEnumerable<(string Id, string Text)> All(string log) =>
        ReportCorpus.CaseNames.Select(id => (Id: id, Text: Of(id, log))).Where(found => found.Text is not null).Select(found => (found.Id, found.Text!));
}
