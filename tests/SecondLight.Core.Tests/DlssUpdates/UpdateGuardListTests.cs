using System.Collections.Frozen;
using SecondLight.Core.DlssUpdates;
using SecondLight.Core.Platform;
using SecondLight.Core.Tests.TestBeds;
using static SecondLight.Core.Tests.DlssUpdates.UpdateBed;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>The one list of guards an update by hand and update all walk, each in its own order.</summary>
[TestClass]
public sealed class UpdateGuardListTests(TestContext testContext)
{
    private static readonly DlssRefusal _added = new(DlssRefusalKind.Held, "a new guard refuses");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task A_guard_added_to_the_list_refuses_an_update_by_hand_and_keeps_the_game_out_of_update_all(bool cheap)
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        GuardSubject subject = await SubjectAsync(bed);
        UpdateGuard[] guards = WithAdded(null, cheap);

        Assert.IsNull(UpdateEligibility.Refusal(UpdateEligibility.Guards, FrozenSet<DlssRefusalKind>.Empty, subject), "the game passes the guards as they are");
        Assert.IsTrue(await UpdateEligibility.PassesAsync(UpdateEligibility.Guards, subject, Behind));
        Assert.AreEqual(_added, UpdateEligibility.Refusal(guards, FrozenSet<DlssRefusalKind>.Empty, subject));
        Assert.IsFalse(await UpdateEligibility.PassesAsync(guards, subject, Behind));
    }

    [TestMethod]
    public async Task An_update_by_hand_skips_a_guard_whose_kind_is_allowed_and_update_all_never_does()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        GuardSubject subject = await SubjectAsync(bed);
        UpdateGuard[] guards = WithAdded(DlssRefusalKind.Held, cheap: true);

        Assert.IsNull(UpdateEligibility.Refusal(guards, FrozenSet.Create(DlssRefusalKind.Held), subject));
        Assert.IsFalse(await UpdateEligibility.PassesAsync(guards, subject, Behind));
    }

    [TestMethod]
    public async Task Update_all_checks_the_cheap_guards_before_the_walk_and_the_costly_ones_only_for_a_game_behind()
    {
        using UpdateBed bed = new(testContext, At(Dlss, "3.7.20"));
        GuardSubject subject = await SubjectAsync(bed);
        List<string> checks = [];
        UpdateGuard[] guards =
        [
            new(null, Cheap: false, _ => Checked(checks, "costly")),
            new(null, Cheap: true, _ => Checked(checks, "cheap")),
        ];

        bool current = await UpdateEligibility.PassesAsync(guards, subject, () => Walk(checks, behind: false));
        string notBehind = string.Join(" ", checks);
        checks.Clear();
        bool behind = await UpdateEligibility.PassesAsync(guards, subject, () => Walk(checks, behind: true));

        Assert.IsFalse(current);
        Assert.AreEqual("cheap walk", notBehind);
        Assert.IsTrue(behind);
        Assert.AreEqual("cheap walk costly", string.Join(" ", checks));
    }

    // The guards as they are, then one that always refuses.
    private static UpdateGuard[] WithAdded(DlssRefusalKind? kind, bool cheap) => [.. UpdateEligibility.Guards, new(kind, cheap, _ => _added)];

    private static Task<bool> Behind() => Task.FromResult(true);

    // Notes the check and passes it.
    private static DlssRefusal? Checked(List<string> checks, string name)
    {
        checks.Add(name);
        return null;
    }

    private static Task<bool> Walk(List<string> checks, bool behind)
    {
        checks.Add("walk");
        return Task.FromResult(behind);
    }

    private async Task<GuardSubject> SubjectAsync(UpdateBed bed) =>
        new(await bed.GameAsync(), new FakeProcesses(), () => FrozenSet<GameIdentity>.Empty, testContext.CancellationToken);
}
