using System.Collections.Frozen;

namespace SecondLight.Core.Diagnosis;

/// <summary>
/// Every verdict the diagnosis gives, by stable id (diagnosis.md, "The verdict catalogue"): the ones the report corpus
/// exercises, and the ones a typed input produces whatever the corpus holds; the spec's other rows come as data in M8. A
/// verdict's actor is its stage's and it is route-failed when its stage is, unless its row says otherwise; its text is the
/// resource <c>Verdict.&lt;id&gt;</c>.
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
        Row("install.opti-no-proxy", VerdictStage.InstallStopped),

        Row("missing.layer", VerdictStage.FileMissing),

        Row("install.beside-launcher", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("loaded.not-started", VerdictStage.NothingLoaded),
        Row("loaded.not-started-no-record", VerdictStage.NothingLoaded),
        Row("loaded.opti-not-run", VerdictStage.NothingLoaded),
        Row("loaded.remix-not-run", VerdictStage.NothingLoaded),
        Row("layer.dxvk-ran-reshade-did-not", VerdictStage.NothingLoaded),
        Row("layer.loaded-no-log", VerdictStage.NothingLoaded),
        Row("layer.not-reached", VerdictStage.NothingLoaded),
        Row("process.proxy-not-loaded", VerdictStage.NothingLoaded),
        Row("process.elsewhere", VerdictStage.NothingLoaded),
        Row("process.starter", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("api.d3d9-device-on-dx11-install", VerdictStage.NothingLoaded, Mark.NotARoute),
        Row("reshade.ran-wrote-no-log", VerdictStage.NothingLoaded, Mark.NotARoute),

        Row("hook.opti-swapchain-refused", VerdictStage.HookRefused),
        Row("hook.upstream-no-ngx-call", VerdictStage.HookRefused),
        // An anti-cheat is about the game, not the route.
        Row("hook.protected-by-anticheat", VerdictStage.HookRefused, Mark.NotARoute),

        Row("feed.no-effect-runtime", VerdictStage.FeedNeverStarted),
        Row("feed.inconclusive-early", VerdictStage.FeedNeverStarted, Mark.NotARoute),
        Row("bridge.no-sr-call", VerdictStage.FeedNeverStarted),

        Row("switch.feeder-ready-not-on", VerdictStage.NotSwitchedOn),
        Row("switch.upstream-no-call", VerdictStage.NotSwitchedOn),
        Row("switch.opti-not-asked", VerdictStage.NotSwitchedOn),

        Row("unseen.addons-loaded-confirm", VerdictStage.CannotSee),
        Row("unseen.helper-only", VerdictStage.CannotSee),
        Row("unseen.opti-mentioned", VerdictStage.CannotSee),
        Row("unseen.bordered-window", VerdictStage.CannotSee),
        Row("unseen.standalone-attached-no-contract", VerdictStage.CannotSee),
        Row("process.not-drawing-yet", VerdictStage.CannotSee),

        // The person said the game closed itself or never started (diagnosis.md, "The person's answer"): that answer is the outcome.
        Row("answer.closed-itself", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.ran-then-closed", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.never-started", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.ran-earlier-never-started", VerdictStage.CannotSee, Mark.PersonsAnswer),
        Row("answer.fault-no-run", VerdictStage.CannotSee, Mark.PersonsAnswer),

        Row("crash.feed-recorded", VerdictStage.AddonCrashed),
        Row("crash.feed-stopped", VerdictStage.AddonCrashed),
        Row("crash.helper-wait-ran-out", VerdictStage.AddonCrashed),
        Row("crash.opti-streamline-dump", VerdictStage.AddonCrashed),
        Row("crash.windows-recorded", VerdictStage.AddonCrashed),

        Row("driver.616-64-fault", VerdictStage.DriverRuntime),
        Row("driver.no-entry-point", VerdictStage.DriverRuntime),

        Row("second-hook.beside-ours", VerdictStage.SecondHook),
    ];

    private static readonly FrozenDictionary<string, VerdictKind> _byId = _all.ToFrozenDictionary(kind => kind.Id, StringComparer.Ordinal);

    [Flags]
    private enum Mark
    {
        None = 0,
        NotARoute = 1,
        PersonsAnswer = 2,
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
        bool personsAnswer = marks.HasFlag(Mark.PersonsAnswer);
        return new(id, stage, personsAnswer ? VerdictActor.Person : ActorAt(stage), RouteFailedAt(stage) && !notARoute, notARoute, personsAnswer);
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
