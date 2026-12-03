using System.Text.Json;
using System.Text.Json.Nodes;

namespace SecondLight.Core.Storage;

/// <summary>
/// Reads a JSON file the tool writes whole and versions (a store file, the install record) and says
/// what it found: missing, present, unreadable for now, damaged, or written by a newer version. The
/// file is untrusted input: capped in size and parsed strictly.
/// </summary>
internal static class VersionedJson
{
    private static readonly JsonDocumentOptions _strict = new() { AllowDuplicateProperties = false };

    /// <summary>
    /// The file at <paramref name="path"/> and its state. A file larger than <paramref name="maxBytes"/>,
    /// a folder, and a file that does not parse, holds a key twice, is not an object or holds a version
    /// under <paramref name="versionKey"/> that is not an integer are damaged, so none is ever rewritten
    /// silently. A version above <paramref name="knownVersion"/> is newer; an absent one is the known one.
    /// </summary>
    public static VersionedRead Read(string path, long maxBytes, string versionKey, int knownVersion)
    {
        FileBytes read = BoundedFile.Read(path, maxBytes);
        return read.State switch
        {
            FileBytesState.Missing => new(JsonFileState.Missing, null),
            FileBytesState.Unreadable => new(JsonFileState.Unreadable, null),
            _ => read.Bytes is { } bytes && Checked(bytes, versionKey, knownVersion) is { } state ? new(state, bytes) : new(JsonFileState.Damaged, null),
        };
    }

    // Present or newer, checked on a pooled document that is gone once checked; null when damaged.
    private static JsonFileState? Checked(byte[] bytes, string versionKey, int knownVersion)
    {
        try
        {
            using var document = JsonDocument.Parse(UntrustedJson.Utf8(bytes), _strict);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!root.TryGetProperty(versionKey, out JsonElement stamped))
            {
                return JsonFileState.Present;
            }

            return stamped.ValueKind == JsonValueKind.Number && stamped.TryGetInt32(out int version)
                ? version > knownVersion ? JsonFileState.Newer : JsonFileState.Present
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// What <see cref="VersionedJson.Read"/> found; <see cref="Json"/> holds the file's bytes for <see cref="JsonFileState.Present"/>
/// and <see cref="JsonFileState.Newer"/>, checked, for a typed read to deserialise.
/// </summary>
internal sealed record VersionedRead(JsonFileState State, byte[]? Json)
{
    /// <summary>The file as one JSON object, to change and write back whole, parsed on first use; null when there are no bytes.</summary>
    public JsonObject? Document => Json is null ? null : field ??= UntrustedJson.ParseObject(Json);
}

/// <summary>The state of a versioned JSON file.</summary>
internal enum JsonFileState
{
    /// <summary>There is no file: empty defaults.</summary>
    Missing,

    /// <summary>A version this build knows, parsed.</summary>
    Present,

    /// <summary>There, but it could not be read now (locked by another program, denied).</summary>
    Unreadable,

    /// <summary>Too large, a folder, not JSON, a key twice, not an object, or a version that is not an integer.</summary>
    Damaged,

    /// <summary>Written by a newer version: read where it can be, never written.</summary>
    Newer,
}
