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
        string[] texts = [.. Enum.GetValues<UninstallRefusal>().Select(reason => Refused(reason).Text)];

        Assert.HasCount(Enum.GetValues<UninstallRefusal>().Length, texts.Distinct());
        Assert.IsTrue(texts.All(text => text.Length > 0));
    }

    // A refusal as the uninstall gives it: a changed backup names its file, and a take-back's transaction refusal is the one a
    // take-back over a removal it cannot finish gives.
    private static UninstallRefused Refused(UninstallRefusal reason) => reason switch
    {
        UninstallRefusal.BackupChanged => new(reason) { Path = "nvngx_dlss.dll" },
        UninstallRefusal.TransactionRefused => (UninstallRefused)TakeBackReport.Stopped(new InstallRefused(InstallRefusal.RemovalUnfinished)),
        _ => new(reason),
    };
}
