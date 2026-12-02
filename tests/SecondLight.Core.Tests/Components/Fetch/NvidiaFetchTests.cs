using SecondLight.Core.Components.Mirror;
using SecondLight.Core.Net;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Executables;

namespace SecondLight.Core.Tests.Components.Fetch;

/// <summary>NVIDIA's raw runtime fetched into the cache, as an install and the DLSS update take it.</summary>
[TestClass]
public sealed class NvidiaFetchTests(TestContext testContext)
{
    [TestMethod]
    public async Task NVIDIAs_raw_runtime_declared_past_256_MiB_is_refused_before_anything_is_kept()
    {
        using ComponentsBed bed = new(testContext);
        BuildEntry entry = await NvidiasDlss();
        _ = bed.Server.AnswerBytes(entry.Url.AbsoluteUri, Runtime(), declaredLength: (256L << 20) + 1);

        NetException failure = await Assert.ThrowsAsync<NetException>(() => bed.Files.FetchBuildAsync(entry, entry.FileName, null, null, bed.Cancellation));

        Assert.AreEqual(NetErrorKind.TooLarge, failure.Kind);
    }

    private static byte[] Runtime() => new TestPe(TestPe.Amd64) { Size = 300_000 }.ToBytes();

    private async Task<BuildEntry> NvidiasDlss() => (await MirrorBed.Captured(testContext)).Pick(BuildFamily.Dlss, null).Entry;
}
