using SecondLight.Core.Install;

namespace SecondLight.Core.Tests.Install;

/// <summary>The words a refused install or uninstall gives the person, one sentence per reason they can act on.</summary>
[TestClass]
public sealed class RefusalTextTests
{
    [TestMethod]
    public void Each_install_refusal_reads_as_its_own_sentence_and_a_bad_plan_as_one()
    {
        string[] own = [.. new[] { InstallRefusal.RecordUnreadable, InstallRefusal.RecordOutsideGameFolder, InstallRefusal.RemovalUnfinished, InstallRefusal.SharedPlacesMissing }.Select(reason => new InstallRefused(reason).Text)];
        string plan = new InstallRefused(InstallRefusal.PlanConflict).Text;

        Assert.HasCount(5, own.Append(plan).Distinct());
        Assert.AreEqual(plan, new InstallRefused(InstallRefusal.PathOutsideGameFolder).Text);
        Assert.IsTrue(own.Append(plan).All(text => text.Length > 0));
    }

    [TestMethod]
    public void Each_uninstall_refusal_reads_as_its_own_sentence()
    {
        string[] texts = [.. Enum.GetValues<UninstallRefusal>().Select(reason => new UninstallRefused(reason).Text)];

        Assert.HasCount(3, texts.Distinct());
        Assert.IsTrue(texts.All(text => text.Length > 0));
    }
}
