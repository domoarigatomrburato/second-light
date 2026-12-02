using System.Text.Json.Serialization;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Records;

/// <summary>
/// The install record as JSON: camelCase keys, enums as kebab-case names (numbers refused), every constructor parameter
/// required and every non-nullable value checked. Unknown keys are ignored. The replay's values are JSON kept as found:
/// install's own context reads and writes them (<c>InstallJsonContext</c>).
/// </summary>
/// <remarks>Every enum the record's typed part reaches is listed in the converters.</remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true,
    Converters =
    [
        typeof(KebabNamedOnly<RecordState>),
        typeof(KebabNamedOnly<EntryClass>),
        typeof(KebabNamedOnly<EntryState>),
        typeof(KebabNamedOnly<FileAttributes>),
        typeof(KebabNamedOnly<BackupKind>),
        typeof(KebabNamedOnly<RegisteredLayer>),
        typeof(KebabNamedOnly<RecordLayer>),
    ])]
[JsonSerializable(typeof(InstallRecord))]
internal sealed partial class RecordJsonContext : JsonSerializerContext;
