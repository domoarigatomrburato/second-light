using System.Text;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Tests.Storage;

/// <summary>The encoding a config file is read in, and that it writes the same bytes back.</summary>
[TestClass]
public sealed class TextEncodingsTests
{
    [TestMethod]
    public void An_odd_length_file_with_early_NULs_comes_back_byte_for_byte() =>
        AssertRoundTrips([.. "k=v\n"u8, 0, 0, 0]);

    [TestMethod]
    public void A_UTF_8_file_with_its_mark_and_an_early_NUL_stays_UTF_8()
    {
        byte[] file = [0xEF, 0xBB, 0xBF, .. "k=v\n"u8, 0, .. "w=\u00e9\n"u8];

        (Encoding encoding, int mark) = TextEncodings.Detect(file);

        Assert.AreEqual((Encoding.UTF8.WebName, 3), (encoding.WebName, mark));
        AssertRoundTrips(file);
    }

    [TestMethod]
    public void UTF_16_bytes_with_a_lone_surrogate_fall_through_without_loss() =>
        AssertRoundTrips([.. Encoding.Unicode.GetBytes("k=v"), 0x00, 0xD8, .. Encoding.Unicode.GetBytes("\n")]);

    [TestMethod]
    public void UTF_16_without_a_mark_is_read_as_such() =>
        Assert.AreEqual("k=v\n", TextEncodings.Decode(Encoding.Unicode.GetBytes("k=v\n")));

    private static void AssertRoundTrips(byte[] file)
    {
        (Encoding encoding, int mark) = TextEncodings.Detect(file);
        CollectionAssert.AreEqual(file, (byte[])[.. file[..mark], .. encoding.GetBytes(encoding.GetString(file, mark, file.Length - mark))]);
    }
}
