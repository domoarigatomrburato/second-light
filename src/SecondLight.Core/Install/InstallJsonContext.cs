using System.Text.Json.Serialization;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Executables;
using SecondLight.Core.Graphics;
using SecondLight.Core.Library.Stores;
using SecondLight.Core.Net;
using SecondLight.Core.Records;
using SecondLight.Core.Routes;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install;

/// <summary>
/// The install record and the failure note as JSON: camelCase keys, enums as kebab-case names (numbers
/// refused), the route by its stable id, every constructor parameter required and every non-nullable
/// value checked. Unknown keys are ignored.
/// </summary>
/// <remarks>Every enum the two reach is listed in the converters; the route's converter comes first, as the first converter that fits wins.</remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true,
    Converters =
    [
        typeof(RouteIdJson),
        typeof(KebabNamedOnly<RecordState>),
        typeof(KebabNamedOnly<Bitness>),
        typeof(KebabNamedOnly<GraphicsApi>),
        typeof(KebabNamedOnly<GameSource>),
        typeof(KebabNamedOnly<EntryClass>),
        typeof(KebabNamedOnly<EntryState>),
        typeof(KebabNamedOnly<FileAttributes>),
        typeof(KebabNamedOnly<BackupKind>),
        typeof(KebabNamedOnly<RegisteredLayer>),
        typeof(KebabNamedOnly<FailureOperation>),
        typeof(KebabNamedOnly<FailureKind>),
        typeof(KebabNamedOnly<FailureOutcome>),
        typeof(KebabNamedOnly<NetErrorKind>),
        typeof(KebabNamedOnly<DriveRoles>),
        typeof(KebabNamedOnly<ReShadeProxy>),
        typeof(KebabNamedOnly<OptiScalerProxy>),
        typeof(KebabNamedOnly<OptiScalerBuildKey>),
        typeof(KebabNamedOnly<NeuralPreset>),
        typeof(KebabNamedOnly<NeuralStyle>),
        typeof(KebabNamedOnly<NeuralPasses>),
        typeof(KebabNamedOnly<OwnFrameGeneration>),
        typeof(KebabNamedOnly<MotionProvider>),
        typeof(KebabNamedOnly<DlssPreset>),
        typeof(KebabNamedOnly<FeederHdr>),
        typeof(KebabNamedOnly<OpticalFlowGrid>),
        typeof(KebabNamedOnly<OpticalFlowLevel>),
        typeof(KebabNamedOnly<FeederPick>),
    ])]
[JsonSerializable(typeof(InstallRecord))]
[JsonSerializable(typeof(FailureNote))]
internal sealed partial class InstallJsonContext : JsonSerializerContext;
