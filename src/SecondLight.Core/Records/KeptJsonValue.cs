using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecondLight.Core.Records;

/// <summary>
/// A replay value as found, JSON null included: a null is read as a JSON value of kind null rather than as no value, so a save
/// writes back the null it read; a key the file does not hold stays null and is left out.
/// </summary>
internal sealed class KeptJsonValue : JsonConverter<JsonElement?>
{
    private static readonly JsonElement _null = JsonElement.Parse("null");

    /// <inheritdoc/>
    public override bool HandleNull => true;

    /// <inheritdoc/>
    public override JsonElement? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? _null : JsonElement.ParseValue(ref reader);

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, JsonElement? value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        (value ?? _null).WriteTo(writer);
    }
}
