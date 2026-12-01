using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Graphics;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>
/// An unlock that cannot be fetched again on a reinstall: the one the previous install placed stays, at its versions, as a
/// ray-reconstruction swap does; and the header records only the components the plan places or keeps.
/// </summary>
[TestClass]
public sealed class MfgKeepTests(TestContext testContext)
{
    // Every file the unlock with its loader placed, as the previous install recorded them.
    private static readonly string[] _placed = [.. MfgBeds.UnlockPaths, KnownFiles.Dinput8, "dinput8.ini"];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(ComponentIds.Mfg)]
    [DataRow(ComponentIds.AsiLoader)]
    public async Task A_fetch_that_failed_on_a_reinstall_keeps_the_working_unlock_at_its_versions(string failed)
    {
        using PlanBed bed = await FailedOnReinstallAsync(failed);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(string.Join(", ", _placed.Select(path => "keep " + path)), plan.Group(MfgBeds.Group));
        Assert.AreEqual("1.0", plan.Header.Components[ComponentIds.Mfg]);
        Assert.AreEqual("1.0", plan.Header.Components[ComponentIds.AsiLoader]);
        Assert.Contains("The RTX 40 multi-frame generation unlock could not be downloaded", plan.Warnings());
        Assert.Contains("the one the previous install placed stays", plan.Warnings());
    }

    [TestMethod]
    public async Task The_kept_unlock_stays_on_disk()
    {
        using PlanBed bed = await FailedOnReinstallAsync(ComponentIds.Mfg);

        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));

        Assert.IsEmpty(_placed.Where(path => !bed.Bed.Exists(path)));
    }

    [TestMethod]
    public async Task A_skipped_unlock_records_no_version_of_it()
    {
        using PlanBed bed = MfgBeds.Game([]);

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.IsFalse(plan.Header.Components.ContainsKey(ComponentIds.Mfg));
        Assert.IsFalse(plan.Header.Components.ContainsKey(ComponentIds.AsiLoader));
    }

    [TestMethod]
    public async Task A_reused_loader_records_the_unlocks_version_and_not_the_loaders()
    {
        using PlanBed bed = MfgBeds.Game([KnownFiles.Version], MfgBeds.ForeignLoader(KnownFiles.Version));

        InstallPlan plan = await bed.PlanAsync(Ct);

        Assert.AreEqual(MfgBeds.Unlock, plan.Group(MfgBeds.Group));
        Assert.IsTrue(plan.Header.Components.ContainsKey(ComponentIds.Mfg));
        Assert.IsFalse(plan.Header.Components.ContainsKey(ComponentIds.AsiLoader));
    }

    [TestMethod]
    public void The_unlock_can_go_in_beside_a_reusable_loader_under_an_imported_name()
    {
        LoaderFacts facts = new(new HashSet<string>([KnownFiles.Version], StringComparer.OrdinalIgnoreCase), Plugins: true);

        LoaderChoice choice = MultiFrameGeneration.LoaderName(facts, new HashSet<string>([KnownFiles.Version]), new HashSet<string>(), reframework: false);

        Assert.IsTrue(choice.CanGoIn);
        Assert.AreEqual(KnownFiles.Version, choice.Reused);
    }

    [TestMethod]
    public void No_name_and_no_reusable_loader_says_the_unlock_cannot_go_in()
    {
        LoaderFacts facts = new(new HashSet<string>([KnownFiles.Version], StringComparer.OrdinalIgnoreCase), Plugins: false);

        LoaderChoice choice = MultiFrameGeneration.LoaderName(facts, new HashSet<string>([KnownFiles.Version]), new HashSet<string>(), reframework: false);

        Assert.IsFalse(choice.CanGoIn);
    }

    // The unlock with its loader as dinput8.dll installed, then component failed's fetch failing.
    private async Task<PlanBed> FailedOnReinstallAsync(string failed)
    {
        PlanBed bed = MfgBeds.Game([KnownFiles.Dinput8]);
        Assert.IsInstanceOfType<InstallCommitted>(await bed.InstallAsync(Ct));
        bed.Files.Fail(failed, "GitHub did not answer");
        return bed;
    }
}
