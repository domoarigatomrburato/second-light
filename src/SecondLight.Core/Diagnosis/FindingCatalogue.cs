using System.Collections.Frozen;

namespace SecondLight.Core.Diagnosis;

/// <summary>
/// Every finding the diagnosis can list under a verdict, by stable id (diagnosis.md, "The answer"): the evidence, with its
/// level given where it is found. Its text is the resource <c>Finding.&lt;id&gt;</c>.
/// </summary>
public static class FindingCatalogue
{
    private static readonly string[] _ids =
    [
        "addon.darker-picture",
        "addon.evaluate-not-hooked",
        "addon.feeder-and-bridge",
        "addon.own-log",
        "addon.untested-runtime",
        "answer.closed-itself",
        "answer.never-started",
        "answer.never-started-anticheat",
        "answer.never-started-protected",
        "bridge.attached-no-frame-line",
        "bridge.log-not-this-launch",
        "driver.evaluate-faults",
        "driver.new-enough",
        "driver.older-than-dlss5",
        "driver.too-old",
        "feed.cost",
        "feed.crash-recorded",
        "feed.external-pacer",
        "feed.frames",
        "feed.helper-wait-ran-out",
        "feed.no-depth",
        "feed.no-effect-runtime",
        "feed.old-log",
        "feed.shader-loaded",
        "feed.shader-not-loaded",
        "feed.stopped",
        "guess.not-opengl",
        "guess.not-vulkan",
        "guess.other-exe",
        "guess.proxy-ignored",
        "helper.connected",
        "helper.frames",
        "helper.never-connected",
        "helper.overlay-drives-32-bit",
        "helper.started",
        "install.launcher",
        "install.not-finished",
        "install.not-finished-network",
        "install.nothing-of-ours",
        "install.record-gone",
        "install.stopped-nothing-here",
        "layer.dxvk-ran-reshade-did-not",
        "layer.loaded-no-log",
        "layer.not-reached",
        "layer.not-registered",
        "loaded.not-started",
        "motion-vectors.alive",
        "motion-vectors.enabled",
        "motion-vectors.not-installed",
        "motion-vectors.zero",
        "ngx.initialised",
        "opti.forwarder-absent",
        "opti.forwarder-found",
        "opti.game-upscaler-recorded",
        "opti.ini-setting",
        "opti.mentioned-not-running",
        "opti.needs-game-upscaler",
        "opti.never-drew",
        "opti.no-log-no-proxy",
        "opti.no-log-yet",
        "opti.not-asked",
        "opti.running",
        "opti.runtime-present",
        "opti.streamline-dump",
        "opti.swapchain-refused",
        "process.loaded-elsewhere",
        "process.none-loaded",
        "process.not-drawing-yet",
        "process.ours-loaded",
        "process.ours-not-loaded",
        "process.runtime-not-loaded-yet",
        "process.starter",
        "remix.log-stale",
        "remix.no-log",
        "reshade.addon-loaded",
        "reshade.closed-before-swapchain",
        "reshade.closed-while-compiling",
        "reshade.compile-failed",
        "reshade.d3d9-device",
        "reshade.late-addon-refused",
        "reshade.log-maybe-foreign",
        "reshade.never-loaded",
        "reshade.no-addons",
        "reshade.no-log",
        "reshade.other-addons",
        "reshade.ran-wrote-no-log",
        "reshade.renodx-still-loading",
        "route.no-frame-log",
        "second-hook.loaded",
        "standalone.contract",
        "standalone.frames",
        "standalone.no-contract",
        "standalone.no-log-yet",
        "standalone.zero-motion",
        "switch.on",
        "upstream.hooked",
        "upstream.no-dlss-call",
        "upstream.no-hook",
        "upstream.set-up-never-ran",
    ];

    private static readonly FrozenDictionary<string, FindingKind> _byId = _ids.ToFrozenDictionary(id => id, id => new FindingKind(id), StringComparer.Ordinal);

    /// <summary>Every finding, by id.</summary>
    public static IReadOnlyList<FindingKind> All { get; } = [.. _ids.Select(id => _byId[id])];

    /// <summary>The finding with the id <paramref name="id"/>.</summary>
    /// <exception cref="KeyNotFoundException">No finding has that id.</exception>
    public static FindingKind Get(string id) =>
        _byId.TryGetValue(id, out FindingKind? kind) ? kind : throw new KeyNotFoundException($"no finding with id {id} in the catalogue");
}
