namespace SecondLight.Core.Diagnosis;

/// <summary>One finding of the catalogue: its stable id, and the resource <c>Finding.&lt;id&gt;</c> its text lives under.</summary>
public sealed class FindingKind
{
    internal FindingKind(string id) => Id = id;

    /// <summary>The stable id tests name the finding by, such as <c>reshade.addon-loaded</c>.</summary>
    public string Id { get; }

    /// <summary>The resource id of the finding's text, which takes numbered placeholders for what it names.</summary>
    public string TextId => "Finding." + Id;
}
