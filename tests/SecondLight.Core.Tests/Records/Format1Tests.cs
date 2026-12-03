using SecondLight.Core.Records;
using SecondLight.Core.Storage;
using SecondLight.Core.Tests.Install;

namespace SecondLight.Core.Tests.Records;

/// <summary>
/// Format 1 frozen (install.md, "Format 1 is frozen"): every record checked in under <c>Records/Format1</c>, one shape the
/// tool writes each, reads, writes back and uninstalls the same way in every build. A new case folder is a new row.
/// </summary>
[TestClass]
public sealed class Format1Tests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    public static IEnumerable<object[]> Cases() => Format1Case.All();

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public async Task A_format_1_record_reads_as_it_always_did(string name)
    {
        var format1 = Format1Case.Named(name);
        using Format1Bed bed = format1.PlantRecord();

        string read = await CaseReads.ReadAsync(bed, Ct);

        Assert.AreEqual(CaseText.ReadPart(format1.ExpectedText), read, $"{name} reads as:\n{read}");
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public async Task A_format_1_record_read_and_saved_again_is_byte_for_byte_the_same(string name)
    {
        var format1 = Format1Case.Named(name);
        using Format1Bed bed = format1.PlantRecord();
        InstallRecord record = await bed.Transaction.RecordAsync(Ct);

        // An uninstall's progress save, its state unchanged.
        await bed.Transaction.Records().SaveAsync(bed.Transaction.Tree.PathOf(bed.Transaction.InstallFolder), record, DiskSeam.Real, Ct);

        Assert.AreEqual(format1.RecordText.ReplaceLineEndings("\n"), bed.RecordOnDisk().ReplaceLineEndings("\n"), name);
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public async Task A_format_1_record_uninstalls_as_it_always_did(string name)
    {
        var format1 = Format1Case.Named(name);
        string expected = CaseText.RunPart(format1.ExpectedText);
        using Format1Bed bed = format1.Plant();

        string run = await CaseRuns.RunAsync(bed, CaseText.IsRecovery(format1.ExpectedText), Ct);

        Assert.AreEqual(expected, run, $"{name} runs as:\n{run}");
    }
}
