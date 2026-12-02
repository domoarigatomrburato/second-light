using System.Text.Json.Serialization;

namespace SecondLight.Core.DlssUpdates;

/// <summary>The kept stamps of NVIDIA's runtimes as JSON: every constructor parameter required and every non-nullable value checked.</summary>
[JsonSourceGenerationOptions(RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(KeptStamps))]
internal sealed partial class DlssUpdatesJsonContext : JsonSerializerContext;
