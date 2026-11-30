using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install;

/// <summary>
/// One key set in a config file the person owns (Remix's <c>rtx.conf</c>): journaled before the write, written atomically, and
/// put back exactly by rollback and uninstall; the file itself is never ours.
/// </summary>
[TestClass]
public sealed class ConfigEditTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    public async Task The_install_sets_the_key_in_place_and_records_the_line_it_found_not_the_file()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);

        _ = await bed.EditedAsync(Ct);

        Assert.AreEqual($"rtx.enableRaytracing = True\n{ConfigEditBeds.Written}\nrtx.fallbackLightMode = 2\n", bed.Conf());
        Assert.IsTrue(await bed.RecordAsync(Ct) is
        {
            Entries: [{ Path: "some.addon64" }],
            ConfigEdits: [{ File: "rtx.conf", Section: null, OriginalLine: $"{GameFolders.RtxNeuralKey} = False", KeyAdded: false, Value: "True", EndedWithNewline: true }],
        });
    }

    [TestMethod]
    [DataRow(RtxConf.KeyFalse)]
    [DataRow(RtxConf.NoFinalNewline)]
    [DataRow(RtxConf.FinalNewline)]
    public async Task Uninstall_puts_the_line_back_and_leaves_the_file_byte_for_byte(RtxConf conf)
    {
        using TransactionBed bed = ConfigEditBeds.Remix(conf);
        TreeSnapshot before = await bed.EditedAsync(Ct);

        Assert.IsTrue((await bed.UninstallFinishedAsync(Ct)).Complete);

        bed.AssertBack(before);
    }

    [TestMethod]
    public async Task A_rollback_after_any_crash_point_leaves_the_file_as_it_was()
    {
        using TransactionBed installed = ConfigEditBeds.Remix(RtxConf.NoFinalNewline);
        TreeSnapshot before = installed.Snapshot();
        int commit = await installed.CommitStepAsync(installed.Edit(), Ct);

        for (int survives = 0; survives < commit; survives++)
        {
            Assert.IsNull(await CrashedAsync(installed, before, survives), $"crash after {survives} changes");
        }
    }

    // How the tree differs from before once a crash after survives changes is recovered.
    private async Task<string?> CrashedAsync(TransactionBed installed, TreeSnapshot before, int survives)
    {
        using TransactionBed bed = installed.Clone();
        bed.Steps = CrashPoints.After(survives);
        _ = await bed.InstallAsync(bed.Edit(), Ct);

        _ = await bed.RecoverAsync(Ct);

        return before.Difference(bed.Snapshot(), "rtx.conf");
    }

    [TestMethod]
    public async Task A_failed_install_puts_the_line_back()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        TreeSnapshot before = bed.Snapshot();

        _ = await bed.FailAtCommitAsync(bed.Edit(), Ct);

        bed.AssertBack(before);
    }

    [TestMethod]
    public async Task Two_keys_of_one_file_are_both_set_and_uninstall_puts_both_back()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        TreeSnapshot before = bed.Snapshot();

        _ = await bed.CommitAsync(bed.EditTwo(), Ct);

        Assert.AreEqual($"rtx.enableRaytracing = True\n{ConfigEditBeds.Written}\nrtx.fallbackLightMode = 3\n", bed.Conf());
        Assert.IsTrue((await bed.UninstallFinishedAsync(Ct)).Complete);
        bed.AssertBack(before);
    }

    [TestMethod]
    public async Task A_failed_install_puts_both_keys_of_one_file_back()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        TreeSnapshot before = bed.Snapshot();

        _ = await bed.FailAtCommitAsync(bed.EditTwo(), Ct);

        bed.AssertBack(before);
    }

    [TestMethod]
    public async Task A_failed_reinstall_that_changed_the_value_hands_back_the_line_the_first_install_wrote()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        _ = await bed.EditedAsync(Ct);
        string installed = bed.Conf();

        await bed.FailedAfterTheEditAsync(bed.Edit("2"), Ct);

        Assert.AreEqual(installed, bed.Conf());
        Assert.IsTrue(await bed.RecordAsync(Ct) is { ConfigEdits: [{ OriginalLine: $"{GameFolders.RtxNeuralKey} = False", Value: "True" }] });
    }

    [TestMethod]
    public async Task A_reinstall_that_sets_the_key_again_keeps_the_first_original()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        TreeSnapshot before = await bed.EditedAsync(Ct);

        _ = await bed.EditedAsync(Ct);

        Assert.IsTrue(await bed.RecordAsync(Ct) is { ConfigEdits: [{ OriginalLine: $"{GameFolders.RtxNeuralKey} = False" }] });
        _ = await bed.UninstallFinishedAsync(Ct);
        bed.AssertBack(before);
    }

    [TestMethod]
    public async Task A_reinstall_that_drops_a_line_the_person_added_puts_it_back_at_uninstall_with_their_original()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        _ = await bed.EditedAsync(Ct);
        string theirs = bed.Conf() + $"{GameFolders.RtxNeuralKey} = Mine\n";
        await File.WriteAllTextAsync(bed.Tree.PathOf("rtx.conf"), theirs, Ct);

        _ = await bed.CommitAsync(bed.Edit("2"), Ct);
        _ = await bed.UninstallFinishedAsync(Ct);

        Assert.AreEqual(theirs.Replace(ConfigEditBeds.Written, $"{GameFolders.RtxNeuralKey} = False", StringComparison.Ordinal), bed.Conf());
    }

    [TestMethod]
    public async Task A_read_only_config_file_stays_read_only_through_the_edit_and_its_undo()
    {
        using TransactionBed bed = ConfigEditBeds.Remix(RtxConf.KeyFalse);
        string conf = bed.Tree.PathOf("rtx.conf");
        File.SetAttributes(conf, FileAttributes.ReadOnly);

        _ = await bed.EditedAsync(Ct);
        FileAttributes installed = File.GetAttributes(conf);
        _ = await bed.UninstallFinishedAsync(Ct);
        FileAttributes uninstalled = File.GetAttributes(conf);
        File.SetAttributes(conf, FileAttributes.Normal);

        Assert.AreEqual($"rtx.enableRaytracing = True\n{GameFolders.RtxNeuralKey} = False\nrtx.fallbackLightMode = 2\n", bed.Conf());
        Assert.IsTrue(installed.HasFlag(FileAttributes.ReadOnly) && uninstalled.HasFlag(FileAttributes.ReadOnly));
    }
}
