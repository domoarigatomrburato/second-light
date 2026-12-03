using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Install;

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// Everything the diagnosis weighs, already read: no rule touches a file, the registry or the clock. Each reading keeps the
/// exception its reader stopped on, so a reader's failure is seen rather than taken for "nothing there".
/// </summary>
/// <param name="Installed">Null without an install record: nothing may be dated "since the install" then.</param>
/// <param name="Install">The folder, the record's replay and the anti-cheat the install found.</param>
/// <param name="Logs">Each log's reading.</param>
/// <param name="Files">The configs beside the game and what it wrote since the install.</param>
/// <param name="Machine">The machine's facts.</param>
/// <param name="Session">What is known of the last session beside its logs.</param>
internal sealed record DiagnosisInput(
    DateTimeOffset? Installed,
    InstallEvidence Install,
    DiagnosisLogs Logs,
    GameFiles Files,
    MachineEvidence Machine,
    SessionEvidence Session);

/// <param name="Folder">The record's answer, the failure note, the recorded files, our markers.</param>
/// <param name="Replay">Install's typed replay; rules read the record through it and the reader's answer, never its JSON.</param>
/// <param name="AntiCheat">The product found beside the game; null with none.</param>
internal sealed record InstallEvidence(EvidenceReading<FolderEvidence> Folder, InstallReplay? Replay, string? AntiCheat);

/// <param name="Sighting">Null unless the watcher saw the game since the install.</param>
/// <param name="Answer">The person's answer to "did the game start?".</param>
/// <param name="Fault">Null unless Windows recorded a fault this session that counted.</param>
internal sealed record SessionEvidence(Sighting? Sighting, PersonsAnswer Answer, WindowsFault? Fault);

internal sealed record DiagnosisLogs(
    LogReading<ReshadeEvidence> Reshade,
    LogReading<FeedEvidence> Feed,
    LogReading<HostEvidence> Host,
    LogReading<BridgeEvidence> Bridge,
    LogReading<SessionLines> OptiScaler,
    EvidenceReading<StandaloneReading> Standalone,
    LogReading<SessionLines> Remix,
    EvidenceReading<IReadOnlyList<DxvkLog>> Dxvk);

/// <param name="ReShadeIni"><c>ReShade.ini</c>.</param>
/// <param name="OptiScalerIni"><c>OptiScaler.ini</c>.</param>
/// <param name="FeedCfg"><c>dlss5-feed.cfg</c>.</param>
/// <param name="Writes">Null when the walk was not made.</param>
internal sealed record GameFiles(
    EvidenceReading<ReShadeIniFacts> ReShadeIni,
    EvidenceReading<OptiScalerIniFacts> OptiScalerIni,
    EvidenceReading<FeedCfgFacts> FeedCfg,
    EvidenceReading<GameWrites>? Writes);

/// <param name="CompatibilityFlags">The executable's, per list that sets any.</param>
/// <param name="VulkanLayers">ReShade's, on the lists the Vulkan loader reads.</param>
/// <param name="ToolElevated">Whether this tool runs as administrator.</param>
/// <param name="Driver">The NVIDIA driver's version (<c>616.86</c>); null when it could not be read.</param>
internal sealed record MachineEvidence(
    EvidenceReading<IReadOnlyList<CompatibilityFlags>> CompatibilityFlags,
    EvidenceReading<IReadOnlyList<VulkanLayerRegistration>> VulkanLayers,
    bool ToolElevated,
    string? Driver);
