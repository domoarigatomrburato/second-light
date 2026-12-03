using SecondLight.Core.Diagnosis;

namespace SecondLight.Core.Tests.Diagnosis;

/// <summary>The verdict catalogue as diagnosis.md's tables give it: ids, classes and texts.</summary>
[TestClass]
public sealed class VerdictCatalogueTests
{
    // diagnosis.md, "not-a-route", with the anti-cheat verdict decided after it; the catalogue ships the ones the corpus exercises.
    private static readonly string[] _notARoute =
    [
        "install.beside-launcher", "feed.inconclusive-early", "layer.runs-as-admin", "api.not-dxgi-rescan", "api.renderer-unreachable",
        "process.no-dxgi", "process.only-ddraw", "api.d3d9-device-on-dx11-install", "process.other-exe-ran", "process.starter",
        "crash.third-party-asi", "opti.proxy-not-loaded", "reshade.ran-wrote-no-log", "hook.protected-by-anticheat",
    ];

    // The verdicts the person's own answer produces: failed whatever their stage.
    private static readonly string[] _failedWhateverTheStage =
    [
        "answer.closed-itself", "answer.ran-then-closed", "answer.never-started", "answer.ran-earlier-never-started", "answer.fault-no-run",
    ];

    public static IEnumerable<object[]> Stages =>
    [
        [VerdictStage.Working, VerdictActor.None, false, VerdictOutcome.Worked],
        [VerdictStage.InstallStopped, VerdictActor.Us, false, VerdictOutcome.NotAResult],
        [VerdictStage.FileMissing, VerdictActor.Antivirus, false, VerdictOutcome.NotAResult],
        [VerdictStage.NothingLoaded, VerdictActor.Us, true, VerdictOutcome.Failed],
        [VerdictStage.HookRefused, VerdictActor.Upstream, true, VerdictOutcome.Failed],
        [VerdictStage.FeedNeverStarted, VerdictActor.Upstream, true, VerdictOutcome.Failed],
        [VerdictStage.NotSwitchedOn, VerdictActor.Person, false, VerdictOutcome.Unknown],
        [VerdictStage.CannotSee, VerdictActor.Us, false, VerdictOutcome.Unknown],
        [VerdictStage.AddonCrashed, VerdictActor.Upstream, true, VerdictOutcome.Failed],
        // The model refused: no verdict of that stage ships in v1.
        [VerdictStage.DriverRuntime, VerdictActor.Nvidia, false, VerdictOutcome.Failed],
        [VerdictStage.SecondHook, VerdictActor.Person, false, VerdictOutcome.Unknown],
    ];

    [TestMethod]
    public void Ids_are_unique_and_well_formed()
    {
        string[] ids = [.. VerdictCatalogue.All.Select(kind => kind.Id)];

        Assert.HasCount(ids.Length, ids.Distinct(StringComparer.Ordinal), "an id is listed twice");
        foreach (string id in ids)
        {
            Assert.IsTrue(CatalogueTexts.IsWellFormedId(id), $"{id} is not lowercase words joined by '-' in parts joined by '.'");
        }
    }

    [TestMethod]
    public void Every_verdict_has_a_stage_an_actor_and_a_text_numbered_from_zero()
    {
        foreach (VerdictKind kind in VerdictCatalogue.All)
        {
            Assert.IsTrue(Enum.IsDefined(kind.Stage), kind.Id);
            Assert.IsTrue(Enum.IsDefined(kind.Actor), kind.Id);
            CatalogueTexts.AssertSentence(kind.TextId);
        }
    }

    [TestMethod]
    public void Every_verdict_text_belongs_to_a_verdict() =>
        CollectionAssert.AreEquivalent(
            VerdictCatalogue.All.Select(kind => kind.TextId).ToArray(),
            CatalogueTexts.IdsStartingWith("Verdict.").ToArray(),
            "a Verdict.* text with no verdict, or a verdict with no text");

    [TestMethod]
    public void The_not_a_route_verdicts_are_the_spec_list() =>
        CollectionAssert.AreEquivalent(
            VerdictCatalogue.All.Select(kind => kind.Id).Intersect(_notARoute, StringComparer.Ordinal).ToArray(),
            VerdictCatalogue.All.Where(kind => kind.NotARoute).Select(kind => kind.Id).ToArray());

    [TestMethod]
    [DynamicData(nameof(Stages))]
    public void A_stage_gives_its_actor_route_class_and_outcome(VerdictStage stage, VerdictActor actor, bool routeFailed, VerdictOutcome outcome)
    {
        VerdictKind[] kinds = [.. VerdictCatalogue.All.Where(kind => kind.Stage == stage)];
        Assert.IsNotEmpty(kinds);

        foreach (VerdictKind kind in kinds.Where(kind => !kind.Id.StartsWith("answer.", StringComparison.Ordinal)))
        {
            Assert.AreEqual(actor, kind.Actor, kind.Id);
        }

        foreach (VerdictKind kind in kinds.Where(kind => !kind.NotARoute))
        {
            Assert.AreEqual(routeFailed, kind.RouteFailed, kind.Id);
        }

        foreach (VerdictKind kind in kinds.Where(kind => !_failedWhateverTheStage.Contains(kind.Id)))
        {
            Assert.IsFalse(kind.ProvesFailure, kind.Id);
            Assert.AreEqual(outcome, kind.Outcome, kind.Id);
        }
    }

    [TestMethod]
    public void No_not_a_route_verdict_offers_another_route()
    {
        foreach (VerdictKind kind in VerdictCatalogue.All.Where(kind => kind.NotARoute))
        {
            Assert.IsFalse(kind.RouteFailed, kind.Id);
        }
    }

    [TestMethod]
    public void The_persons_answer_is_a_failure()
    {
        foreach (string id in _failedWhateverTheStage)
        {
            VerdictKind kind = VerdictCatalogue.Get(id);
            Assert.IsTrue(kind.ProvesFailure, id);
            Assert.AreEqual(VerdictOutcome.Failed, kind.Outcome, id);
        }

        CollectionAssert.AreEquivalent(_failedWhateverTheStage, VerdictCatalogue.All.Where(kind => kind.ProvesFailure).Select(kind => kind.Id).ToArray());
        foreach (VerdictKind kind in VerdictCatalogue.All.Where(kind => kind.Id.StartsWith("answer.", StringComparison.Ordinal)))
        {
            Assert.AreEqual((VerdictStage.CannotSee, VerdictActor.Person, false), (kind.Stage, kind.Actor, kind.RouteFailed), kind.Id);
        }
    }

    [TestMethod]
    public void An_unknown_id_is_refused() =>
        Assert.ThrowsExactly<KeyNotFoundException>(() => VerdictCatalogue.Get("install.never-heard-of"));
}
