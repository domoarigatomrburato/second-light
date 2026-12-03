using System.Net;
using SecondLight.Core.Net;

namespace SecondLight.Core.Tests.Net;

/// <summary>A download's digest is taken while it is written, across cut and resumed attempts.</summary>
[TestClass]
public sealed class ResumeDigestTests(TestContext testContext)
{
    private static readonly byte[] _body = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private static Sha256Verification BodyDigest => new(CacheFixtures.DigestOf(_body));

    [TestMethod]
    public async Task A_resumed_download_passes_the_check_of_the_whole_file_s_digest()
    {
        using CacheBed bed = new(testContext, TestBed.ImmediateRetries);
        CutThenResume(bed.Server, _body[..4]);

        CachedFile file = await bed.Download(BodyDigest, CacheBed.BinName);

        Assert.IsTrue(CacheFiles.Holds(file.Path, _body));
    }

    [TestMethod]
    public async Task A_download_that_starts_over_is_checked_on_the_new_bytes_alone()
    {
        using CacheBed bed = new(testContext, TestBed.ImmediateRetries);
        _ = bed.Server.AnswerBytes(CacheBed.Url, [9, 9, 9, 9], declaredLength: 10).AnswerBytes(CacheBed.Url, _body);

        CachedFile file = await bed.Download(BodyDigest, CacheBed.BinName);

        Assert.IsTrue(CacheFiles.Holds(file.Path, _body));
    }

    [TestMethod]
    public async Task A_resumed_download_whose_kept_start_is_not_the_file_s_is_refused_and_removed()
    {
        using CacheBed bed = new(testContext, TestBed.ImmediateRetries);
        CutThenResume(bed.Server, [9, 9, 9, 9]);

        NetException failure = await bed.DownloadFails(BodyDigest, CacheBed.BinName);

        Assert.AreEqual(VerificationProblem.DigestMismatch, Assert.IsInstanceOfType<VerificationFailedDetail>(failure.Detail).Problem);
        Assert.IsEmpty(bed.Files.Cached);
    }

    [TestMethod]
    public async Task A_checked_download_that_stays_cut_is_reported_as_cut_and_leaves_nothing()
    {
        using CacheBed bed = new(testContext, TestBed.SingleAttempt);
        _ = bed.Server.AnswerBytes(CacheBed.Url, _body[..4], declaredLength: 10);

        NetException failure = await bed.DownloadFails(BodyDigest, CacheBed.BinName);

        Assert.AreEqual(NetErrorKind.Cut, failure.Kind);
        Assert.IsEmpty(bed.Files.Cached);
    }

    /// <summary>The first answer is cut after <paramref name="start"/>, 4 of 10 bytes; the next sends the body's rest with a 206.</summary>
    private static void CutThenResume(FakeServer server, byte[] start) =>
        server
            .AnswerBytes(CacheBed.Url, start, declaredLength: 10)
            .AnswerBytes(CacheBed.Url, _body[4..], status: HttpStatusCode.PartialContent, headers: ("Content-Range", "bytes 4-9/10"));
}
