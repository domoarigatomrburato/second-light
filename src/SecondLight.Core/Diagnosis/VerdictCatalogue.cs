using System.Collections.Frozen;

namespace SecondLight.Core.Diagnosis;

/// <summary>
/// Every verdict the diagnosis can give, by stable id (diagnosis.md, "The verdict catalogue"). A verdict's actor is its
/// stage's and it is route-failed when its stage is, unless its row says otherwise; its text is the resource
/// <c>Verdict.&lt;id&gt;</c>.
/// </summary>
public static class VerdictCatalogue
{
    private static readonly VerdictKind[] _all =
    [
        Row("working", VerdictStage.Working),

        Row("install.nothing", VerdictStage.InstallStopped),
        Row("install.crashed", VerdictStage.InstallStopped),
        Row("install.disk-full", VerdictStage.InstallStopped),
        Row("install.stopped-by-reason", VerdictStage.InstallStopped),
        Row("install.net-stopped", VerdictStage.InstallStopped),
        Row("install.unfinished", VerdictStage.InstallStopped),
        Row("uninstall.incomplete", VerdictStage.InstallStopped),
        Row("install.opti-wrong-release", VerdictStage.InstallStopped),
        Row("install.opti-no-proxy", VerdictStage.InstallStopped),

        Row("missing.proxy", VerdictStage.FileMissing),
        Row("missing.dxvk", VerdictStage.FileMissing),
        Row("missing.files", VerdictStage.FileMissing),
        Row("missing.layer", VerdictStage.FileMissing),
        Row("missing.layer-bitness", VerdictStage.FileMissing),
        Row("missing.opti-ini", VerdictStage.FileMissing),
        Row("missing.shader", VerdictStage.FileMissing),
        Row("missing.runtime-standalone", VerdictStage.FileMissing),
        Row("missing.uplift-runtime", VerdictStage.FileMissing),
        Row("remix.runtime-gone", VerdictStage.FileMissing),

        Row("install.beside-launcher", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("loaded.not-started", VerdictStage.NothingLoaded),
        Row("loaded.not-started-no-record", VerdictStage.NothingLoaded),
        // "Play once": a game never seen running is offered no route (diagnosis.md, "Try another route").
        Row("loaded.installed-after-run", VerdictStage.NothingLoaded, Mark.NoRouteFailure),
        Row("loaded.looks-ran-not-loaded", VerdictStage.NothingLoaded),
        Row("loaded.opti-not-run", VerdictStage.NothingLoaded),
        Row("loaded.remix-not-run", VerdictStage.NothingLoaded),
        Row("layer.dxvk-ran-reshade-did-not", VerdictStage.NothingLoaded),
        Row("layer.dxvk-ran-reshade-did-not-registered-everywhere", VerdictStage.NothingLoaded),
        Row("layer.runs-as-admin", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("layer.name-clash-32bit", VerdictStage.NothingLoaded),
        Row("layer.loaded-no-log", VerdictStage.NothingLoaded),
        Row("layer.not-reached", VerdictStage.NothingLoaded),
        Row("process.proxy-not-loaded", VerdictStage.NothingLoaded),
        Row("opti.proxy-not-loaded", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("process.other-exe-ran", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("process.other-folder", VerdictStage.NothingLoaded),
        Row("process.elsewhere", VerdictStage.NothingLoaded),
        Row("process.starter", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("process.no-dxgi", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("process.only-ddraw", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("api.not-dxgi-rescan", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("api.renderer-unreachable", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("api.d3d9-device-on-dx11-install", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("api.vulkan-on-d3d-optiscaler", VerdictStage.NothingLoaded),
        Row("reshade.ran-wrote-no-log", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("process.ours-loaded-no-log", VerdictStage.NothingLoaded),
        Row("uplift.beside-other", VerdictStage.NothingLoaded),
        Row("uplift.runtime-beside-exe", VerdictStage.NothingLoaded),

        Row("hook.opti-swapchain-refused", VerdictStage.HookRefused),
        Row("hook.upstream-no-ngx-call", VerdictStage.HookRefused),
        Row("hook.d3d12-redist", VerdictStage.HookRefused),
        // An anti-cheat is about the game, not the route.
        Row("hook.protected-by-anticheat", VerdictStage.HookRefused, Mark.NotARoute),

        Row("feed.no-effect-runtime", VerdictStage.FeedNeverStarted),
        Row("feed.inconclusive-early", VerdictStage.FeedNeverStarted, Mark.NotARoute),
        Row("feed.started-and-closed", VerdictStage.FeedNeverStarted),
        Row("feed.no-runtime-resource-build", VerdictStage.FeedNeverStarted),
        Row("feed.old-compiler", VerdictStage.FeedNeverStarted),
        Row("bridge.no-frame-called", VerdictStage.FeedNeverStarted),
        Row("bridge.no-call", VerdictStage.FeedNeverStarted),
        Row("bridge.attached-no-frame-optical-flow", VerdictStage.FeedNeverStarted),
        Row("bridge.no-sr-call", VerdictStage.FeedNeverStarted),
        Row("remix.neural-never-started", VerdictStage.FeedNeverStarted),
        Row("remix.neural-skipped", VerdictStage.FeedNeverStarted),
        Row("remix.no-neural-pass", VerdictStage.FeedNeverStarted),
        Row("remix.never-attempted", VerdictStage.FeedNeverStarted),
        Row("addon.no-frame", VerdictStage.FeedNeverStarted),
        Row("uplift.switched-on-no-frame", VerdictStage.FeedNeverStarted),

        Row("switch.feeder-ready-not-on", VerdictStage.NotSwitchedOn),
        Row("switch.addon-off", VerdictStage.NotSwitchedOn),
        Row("switch.upstream-off", VerdictStage.NotSwitchedOn),
        Row("switch.upstream-no-call", VerdictStage.NotSwitchedOn),
        Row("switch.opti-not-asked", VerdictStage.NotSwitchedOn),
        Row("switch.opti-never-drew", VerdictStage.NotSwitchedOn),
        Row("switch.remix-off", VerdictStage.NotSwitchedOn),
        Row("switch.bridge-substitute-off", VerdictStage.NotSwitchedOn),
        Row("switch.uplift-not-ticked", VerdictStage.NotSwitchedOn),
        Row("switch.no-log-from-addon", VerdictStage.NotSwitchedOn),
        Row("switch.standalone-set-up-no-frame", VerdictStage.NotSwitchedOn),

        Row("unseen.addons-loaded-confirm", VerdictStage.CannotSee),
        Row("unseen.bridge-frames-no-proof", VerdictStage.CannotSee),
        Row("unseen.bridge-d3d12", VerdictStage.CannotSee),
        Row("unseen.helper-only", VerdictStage.CannotSee),
        Row("unseen.opti-mentioned", VerdictStage.CannotSee),
        Row("unseen.remix-silent", VerdictStage.CannotSee),
        Row("unseen.dlss-called-no-frame", VerdictStage.CannotSee),
        Row("unseen.log-off", VerdictStage.CannotSee),
        Row("unseen.process-protected-ran", VerdictStage.CannotSee),
        Row("unseen.bordered-window", VerdictStage.CannotSee),
        Row("unseen.opti-loaded-no-log", VerdictStage.CannotSee),
        Row("unseen.standalone-attached-no-contract", VerdictStage.CannotSee),
        Row("process.not-drawing-yet", VerdictStage.CannotSee),
        Row("process.protected", VerdictStage.CannotSee),
        Row("process.no-record-to-read-against", VerdictStage.CannotSee),

        // The person said the game closed itself or never started (diagnosis.md, "The person's answer"): that answer is the outcome.
        Row("answer.closed-itself", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.ran-then-closed", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.never-started", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.ran-earlier-never-started", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.fault-no-run", VerdictStage.CannotSee, Mark.PersonsAnswer),

        Row("crash.feed-recorded", VerdictStage.AddonCrashed),
        Row("crash.in-game-code", VerdictStage.AddonCrashed, Mark.NoRouteFailure),
        Row("crash.third-party-asi", VerdictStage.AddonCrashed, Mark.NotARoute),
        Row("crash.in-runtime", VerdictStage.AddonCrashed),
        Row("crash.create-feature", VerdictStage.AddonCrashed),
        Row("crash.feed-stopped", VerdictStage.AddonCrashed),
        Row("crash.helper-device-lost", VerdictStage.AddonCrashed),
        Row("crash.helper-no-feature", VerdictStage.AddonCrashed),
        Row("crash.helper-wait-ran-out", VerdictStage.AddonCrashed),
        Row("crash.uplift-helper", VerdictStage.AddonCrashed),
        Row("crash.bridge-crashed", VerdictStage.AddonCrashed),
        Row("crash.bridge-stopped", VerdictStage.AddonCrashed),
        Row("crash.opti-after-draw", VerdictStage.AddonCrashed),
        Row("crash.opti-streamline-dump", VerdictStage.AddonCrashed),
        Row("crash.upstream-device-recreated", VerdictStage.AddonCrashed),
        Row("crash.windows-recorded", VerdictStage.AddonCrashed),

        Row("model.opti-refused", VerdictStage.ModelRefused),
        Row("model.ngx-refused-feature", VerdictStage.ModelRefused),
        Row("model.ngx-refused", VerdictStage.ModelRefused),
        Row("model.no-dlss-in-process", VerdictStage.ModelRefused),

        Row("driver.616-64-fault", VerdictStage.DriverRuntime),
        Row("driver.no-entry-point", VerdictStage.DriverRuntime),
        Row("driver.feeder-versions-mismatch", VerdictStage.DriverRuntime),
        Row("driver.feeder-two-addons", VerdictStage.DriverRuntime),

        Row("second-hook.beside-ours", VerdictStage.SecondHook),
        // The route's chain was not what the game ran, whatever the picture showed.
        Row("reshade.d3d9-before-dxvk", VerdictStage.SecondHook, Mark.ProvesFailure),
    ];

    private static readonly FrozenDictionary<string, VerdictKind> _byId = _all.ToFrozenDictionary(kind => kind.Id, StringComparer.Ordinal);

    [Flags]
    private enum Mark
    {
        None = 0,
        NotARoute = 1,
        NoRouteFailure = 2,
        ProvesFailure = 4,
        PersonsAnswer = ProvesFailure | 8,
    }

    /// <summary>Every verdict, in the order of the chain.</summary>
    public static IReadOnlyList<VerdictKind> All => _all;

    /// <summary>The verdict with the id <paramref name="id"/>.</summary>
    /// <exception cref="KeyNotFoundException">No verdict has that id.</exception>
    public static VerdictKind Get(string id) =>
        _byId.TryGetValue(id, out VerdictKind? kind) ? kind : throw new KeyNotFoundException($"no verdict with id {id} in the catalogue");

    private static VerdictKind Row(string id, VerdictStage stage, Mark marks = Mark.None)
    {
        bool notARoute = marks.HasFlag(Mark.NotARoute);
        bool routeFailed = RouteFailedAt(stage) && !notARoute && !marks.HasFlag(Mark.NoRouteFailure);
        VerdictActor actor = marks.HasFlag(Mark.PersonsAnswer) ? VerdictActor.Person : ActorAt(stage);
        return new(id, stage, actor, routeFailed, notARoute, marks.HasFlag(Mark.ProvesFailure));
    }

    private static bool RouteFailedAt(VerdictStage stage) =>
        stage is VerdictStage.NothingLoaded or VerdictStage.HookRefused or VerdictStage.FeedNeverStarted or VerdictStage.AddonCrashed or VerdictStage.ModelRefused;

    private static VerdictActor ActorAt(VerdictStage stage) => stage switch
    {
        VerdictStage.Working => VerdictActor.None,
        VerdictStage.FileMissing => VerdictActor.Antivirus,
        VerdictStage.HookRefused or VerdictStage.FeedNeverStarted or VerdictStage.AddonCrashed or VerdictStage.ModelRefused => VerdictActor.Upstream,
        VerdictStage.NotSwitchedOn or VerdictStage.SecondHook => VerdictActor.Person,
        VerdictStage.DriverRuntime => VerdictActor.Nvidia,
        _ => VerdictActor.Us,
    };
}
