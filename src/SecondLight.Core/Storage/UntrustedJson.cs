using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace SecondLight.Core.Storage;

/// <summary>Reads JSON that is untrusted input: capped in size, and nothing when unreadable, malformed or of another shape.</summary>
internal static class UntrustedJson
{
    /// <summary>The parsed JSON file; null when it is missing, larger than <paramref name="maxBytes"/>, unreadable or malformed.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<JsonDocument?> ReadAsync(string path, long maxBytes, CancellationToken cancellationToken)
    {
        byte[]? bytes = await BoundedFile.ReadAsync(path, maxBytes, cancellationToken);
        if (bytes is null)
        {
            return null;
        }

        try
        {
            return JsonDocument.Parse(Utf8(bytes));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The JSON file read as <typeparamref name="T"/>; null when it is missing, larger than <paramref name="maxBytes"/>, unreadable, malformed or of another shape.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<T?> ReadAsync<T>(string path, long maxBytes, JsonTypeInfo<T> type, CancellationToken cancellationToken)
        where T : class
    {
        byte[]? bytes = await BoundedFile.ReadAsync(path, maxBytes, cancellationToken);
        if (bytes is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(Utf8(bytes).Span, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The bytes parsed as one JSON object, to change and write back whole; null when they are not
    /// JSON, hold a key twice, or are another kind of value. The caller caps the size it reads.
    /// </summary>
    public static JsonObject? ParseObject(byte[] bytes)
    {
        try
        {
            return JsonNode.Parse(Utf8(bytes).Span, null, new JsonDocumentOptions { AllowDuplicateProperties = false }) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// What <paramref name="deserialize"/> reads from untrusted JSON; the default, with the reason in <paramref name="problem"/>,
    /// when the JSON is of another shape (a wrong type, a name no enum member has, a number out of range).
    /// </summary>
    public static T? Read<T>(Func<T?> deserialize, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(deserialize);
        try
        {
            problem = null;
            return deserialize();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or NotSupportedException)
        {
            problem = e.Message;
            return default;
        }
    }

    /// <summary>A JSON file's bytes without the UTF-8 byte order mark some tools save, which the parsers refuse.</summary>
    public static ReadOnlyMemory<byte> Utf8(byte[] bytes) => bytes.AsMemory(bytes is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0);

    /// <summary>A string property of a JSON object; null when absent or of another type.</summary>
    public static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>A boolean property of a JSON object; null when absent or of another type.</summary>
    public static bool? Flag(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    /// <summary>The elements of an array property of a JSON object; none when absent or of another type.</summary>
    public static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];
}
