using System.Text.Json;
using System.Text.Json.Nodes;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// One case of the corpus (diagnosis.md, "The language-neutral fixture"), <c>Cases/&lt;issue&gt;.json</c>: the report it comes
/// from, the verdict the person's machine printed (kept for reference, not asserted), the <see cref="CaseInputs"/> the report
/// gives, and the answer expected of the diagnosis.
/// </summary>
/// <param name="Id">The report's name, its issue number as the file is named.</param>
/// <param name="Source">The report's path under the corpus folder.</param>
/// <param name="Printed">The verdict sentence the person's machine printed, or null when the report carries none.</param>
/// <param name="Inputs">The inputs, as checked in.</param>
/// <param name="Expected">What the diagnosis answers.</param>
internal sealed record CorpusCase(string Id, string Source, string? Printed, JsonObject Inputs, CaseExpected Expected)
{
    /// <summary>The case named <paramref name="name"/>.</summary>
    public static CorpusCase Named(string name) =>
        JsonSerializer.Deserialize<CorpusCase>(ReportCorpus.CaseText(name), CaseInputs.Json) ?? throw new InvalidDataException($"case {name} is empty");
}

/// <param name="VerdictId">The verdict's id in the catalogue.</param>
/// <param name="Stage">The verdict's stage, by name.</param>
/// <param name="Ran">The logs show the game ran with this install.</param>
/// <param name="NeverRan">The verdict rests on there being no log.</param>
/// <param name="Route">The route the diagnosis names, empty when it names none.</param>
/// <param name="Findings">The findings, in order.</param>
internal sealed record CaseExpected(string VerdictId, string Stage, bool Ran, bool NeverRan, string Route, IReadOnlyList<CaseFinding> Findings);

/// <param name="Level">ok, warn, bad or info.</param>
/// <param name="Id">The finding's id.</param>
internal sealed record CaseFinding(string Level, string Id);
