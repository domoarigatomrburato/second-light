using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Diagnosis.Rules;

/// <summary>
/// Everything the diagnosis weighs, already read: no rule touches a file, the registry or the clock. Each reading keeps the
/// exception its reader stopped on, so a reader's failure is seen rather than taken for "nothing there". Rules read the record
/// through install's typed contract (the reader's answer, <see cref="FolderEvidence.Replay"/>, the failure note), never its JSON.
/// <see cref="Installed"/> is null without an install record: nothing may be dated "since the install" then; the anti-cheat is
/// null when the install found none beside the game.
/// </summary>
internal sealed record DiagnosisInput(
    DateTimeOffset? Installed,
    EvidenceReading<FolderEvidence> Folder,
    string? AntiCheat,
    DiagnosisLogs Logs,
    GameFiles Files,
    MachineEvidence Machine,
    SessionEvidence Session);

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
    EvidenceReading<IReadOnlyList<DxvkLog>> Dxvk)
{
    /// <summary>
    /// Step 9's decisive lines of the feed, helper and ReShade logs, joined when asked. Changed from the reference, which joined the
    /// helper's log always: it joins only when its run is tied to the feed's last <c>host spawned</c> (diagnosis.md, "Reading another
    /// game's log as this one's"), or a previous launch's helper frames would read as <c>working</c>.
    /// </summary>
    public DecisiveEvidence Decisive =>
        DecisiveEvidence.Join(Feed.Evidence, Feed.Evidence is { } feed && Host.Evidence is { } host && host.TiedTo(feed).Tied ? host : null, Reshade.Evidence);
}

/// <summary>The configs beside the game, and the walk of what it wrote since the install (null when the walk was not made).</summary>
internal sealed record GameFiles(
    EvidenceReading<ReShadeIniFacts> ReShadeIni,
    EvidenceReading<OptiScalerIniFacts> OptiScalerIni,
    EvidenceReading<FeedCfgFacts> FeedCfg,
    EvidenceReading<GameWrites>? Writes);

/// <summary>ReShade's Vulkan layers are judged by <see cref="VulkanLayerReach"/>; the driver (<c>616.86</c>) is null when it could not be read.</summary>
internal sealed record MachineEvidence(
    EvidenceReading<IReadOnlyList<CompatibilityFlags>> CompatibilityFlags,
    EvidenceReading<IReadOnlyList<VulkanLayerRegistration>> VulkanLayers,
    bool ToolElevated,
    string? Driver);
