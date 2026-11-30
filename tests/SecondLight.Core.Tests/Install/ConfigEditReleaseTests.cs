using SecondLight.Core.Install;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// A config edit beside the transaction: released when a route no longer makes it, left when the person changed the key,
/// skipped when the key already holds the value, said in the preview, and refused when the file is not there.
/// </summary>
[TestClass]
public sealed class ConfigEditReleaseTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task A_route_that_no_longer_sets_the_key_puts_its_line_back_at_commit()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        string conf = bed.Conf();
        _ = await bed.EditedAsync(Ct);

        _ = await bed.CommitAsync(bed.NoEdit(), Ct);

        Assert.AreEqual(conf, bed.Conf());
        Assert.IsTrue(await bed.RecordAsync(Ct) is { ConfigEdits: [], Releasing: null });
    }

    [TestMethod]
    public async Task A_key_the_person_changed_since_stays_theirs_at_uninstall()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        _ = await bed.EditedAsync(Ct);
        string changed = bed.Conf().Replace(ConfigEditBeds.Written, $"{GameFolders.RtxNeuralKey} = Maybe", StringComparison.Ordinal);
        await File.WriteAllTextAsync(bed.Tree.PathOf("rtx.conf"), changed, Ct);

        _ = await bed.UninstallFinishedAsync(Ct);

        Assert.AreEqual(changed, bed.Conf());
    }

    [TestMethod]
    public async Task A_key_already_holding_the_value_is_neither_written_nor_recorded()
    {
        using TransactionBed bed = new(TreeFile.Text("rtx.conf", ConfigEditBeds.Written + "\n"));

        DateTime written = File.GetLastWriteTimeUtc(bed.Tree.PathOf("rtx.conf"));

        _ = await bed.EditedAsync(Ct);

        Assert.IsTrue(await bed.RecordAsync(Ct) is { ConfigEdits: [] });
        Assert.AreEqual(written, File.GetLastWriteTimeUtc(bed.Tree.PathOf("rtx.conf")));
    }

    [TestMethod]
    public async Task The_preview_says_the_one_line_outside_the_written_files()
    {
        using RefusalBed bed = new(GameFolders.Remix(RtxConf.FinalNewline));

        InstallPreview preview = await bed.PreviewAsync(bed.Request(bed.Bed.Edit()), Ct);

        Assert.IsTrue(preview.Written is [{ Path: "some.addon64" }]);
        Assert.Contains(
            $"outside: rtx.conf ({ConfigEditBeds.Written} - this one line, nothing else in the file is touched). 'uninstall' puts the line back as it was.",
            preview.Lines());
    }

    [TestMethod]
    public async Task A_config_file_that_is_not_there_refuses_the_install_and_fails_it_writing_nothing()
    {
        using RefusalBed bed = new();
        TreeSnapshot before = bed.Bed.Snapshot();

        InstallCheck check = await bed.CheckAsync(bed.Request(bed.Bed.Edit()), Ct);
        _ = await bed.Bed.InstallAsAsync<InstallFailed>(bed.Bed.Edit(), Ct);

        Assert.AreEqual("Unreadable", check.Kinds());
        before.AssertSame(bed.Bed.Snapshot());
    }
}
