using SecondLight.Core.Diagnosis.Evidence;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The standalone add-on's log: one file for every game, its last session, its kinds, and whose it can be.</summary>
[TestClass]
public sealed class StandaloneLogTests
{
    private static readonly DateTimeOffset _installed = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);



    [TestMethod]
    public void A_frame_and_a_contract_are_read_with_their_number_and_detail()
    {
        // Cases 761 and 744; the failure as routes.py's _analyse_standalone reads it.
        SessionLines lines = StandaloneLog.Evidence(
            "22:50:54.846 standalone contract ready: NR=feature 18 active passes=1 requested=1 at 3840x2160, DLAA (DLAA preset L) -> 3840x2160, DLSS-G=ready\n"
            + "22:50:55.028 on-present frame 7200: NR=Success passes=1 pass2_evals=0 pass3_evals=0, DLAA=Success, model=2\n"
            + "22:50:56.000 standalone pipeline FAILED at create NR feature \n");

        Assert.AreEqual(7200, lines.Last(StandaloneLog.Frame)!.Value);
        Assert.AreEqual("create NR feature", lines.Last(StandaloneLog.PipelineFailed)!.Value);
        StringAssert.StartsWith(lines.Last(StandaloneLog.ContractReady)!.Value, "NR=feature 18", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_frame_number_too_large_for_a_number_is_none() =>
        Assert.IsNull(StandaloneLog.Evidence("10:00:00.000 on-present frame 99999999999999999999: NR=Success").Last(StandaloneLog.Frame)!.Value);

    [TestMethod]
    public void The_session_is_cut_at_the_last_attach_line()
    {
        const string text = "09:00:00.000 dlssnr attached; requested profile=sRGB\n09:00:01.000 on-present frame 5: NR=Success\n"
            + "10:00:00.000 dlssnr attached; requested profile=sRGB\n10:00:01.000 standalone session ending\n";

        SessionLines lines = StandaloneLog.Evidence(text);

        Assert.IsFalse(lines.Has(StandaloneLog.Frame));
        Assert.IsTrue(lines.Has(StandaloneLog.SessionEnding));
        Assert.AreEqual(2, lines.Count);
    }

    [TestMethod]
    public void The_log_is_in_the_local_app_data_folder_and_nowhere_without_one()
    {
        Assert.AreEqual(Path.Join("L", "RHI", "Logs", "standalone-dlssnr.log"), StandaloneLog.PathIn(new HostFolders(null, "L", null, null, null)));
        Assert.IsNull(StandaloneLog.PathIn(new HostFolders(null, null, null, null, null)));
    }

    [TestMethod]
    [DynamicData(nameof(EvidenceLogs.Standalone), typeof(EvidenceLogs))]
    public void Every_corpus_log_reads_without_a_reader_failure(string id)
    {
        var reading = LogReading.Of(LogText.Of(EvidenceLogs.Text(id, "standalone"), _installed), _installed, StandaloneLog.Evidence);

        Assert.IsNull(reading.Failure);
        Assert.IsNotNull(reading.Evidence);
    }

}
