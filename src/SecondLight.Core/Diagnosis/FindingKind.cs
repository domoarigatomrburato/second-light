namespace SecondLight.Core.Diagnosis;

/// <summary>
/// One finding of the catalogue: its stable id, and the resource <c>Finding.&lt;id&gt;</c> its text lives under. The text is
/// the finding's title, localised; its detail is unlocalised evidence (a log line, a path, a number) that the rule passes
/// beside the kind. The level is not the kind's: the rule that finds it gives it (a second DLSS hook is bad, and only a warning
/// beside a working pass).
/// </summary>
public sealed class FindingKind
{
    internal FindingKind(string id) => Id = id;

    /// <summary>The stable id tests name the finding by, such as <c>reshade.addon-loaded</c>.</summary>
    public string Id { get; }

    /// <summary>The resource id of the finding's text, which takes numbered placeholders for what it names.</summary>
    public string TextId => "Finding." + Id;

    /// <summary>The finding's title with <paramref name="values"/> in its placeholders.</summary>
    /// <exception cref="ArgumentException">The text takes another count of values.</exception>
    public string Text(params object?[] values) => CatalogueText.Format(TextId, values);
}
