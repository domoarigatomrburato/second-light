using SecondLight.Core.Diagnosis.Evidence;

namespace SecondLight.Core.Tests.Diagnosis.Evidence;

/// <summary>The numbers and sizes add-on logs print: a decimal comma or point, refused rather than thrown at when they are not numbers.</summary>
[TestClass]
public sealed class LogNumbersTests
{
    [TestMethod]
    [DataRow("0,75", 0.75)]
    [DataRow("7.41", 7.41)]
    [DataRow("12", 12.0)]
    [DataRow("-3,5", -3.5)]
    [DataRow("0.001", 0.001)]
    [DataRow("007", 7.0)]
    public void A_decimal_comma_and_a_decimal_point_read_alike(string token, double expected) => Assert.AreEqual(expected, LogNumbers.Decimal(token));

    [TestMethod]
    [DataRow("1.2.3")]
    [DataRow("1,2,3")]
    [DataRow("1.234,5")]
    [DataRow("1e5")]
    [DataRow("")]
    [DataRow(" 7.41")]
    [DataRow("7.")]
    [DataRow(".5")]
    [DataRow("NaN")]
    [DataRow("0x10")]
    [DataRow("7.41 ms")]
    public void A_token_that_is_not_a_plain_number_is_refused_without_raising(string token) => Assert.IsNull(LogNumbers.Decimal(token));

    [TestMethod]
    public void A_missing_token_is_refused() => Assert.IsNull(LogNumbers.Decimal(null));

    [TestMethod]
    public void A_number_too_large_for_a_double_is_refused() => Assert.IsNull(LogNumbers.Decimal(new string('9', 400)));

    [TestMethod]
    [DataRow("1920x1080", 1920, 1080)]
    [DataRow("2560X1440", 2560, 1440)]
    [DataRow("0x0", 0, 0)]
    public void A_size_is_read_as_its_width_and_height(string token, int width, int height) => Assert.AreEqual(new PixelSize(width, height), PixelSize.Parse(token));

    [TestMethod]
    [DataRow("1920*1080")]
    [DataRow("1920x")]
    [DataRow("x1080")]
    [DataRow("1920x1080x3")]
    [DataRow("-1920x1080")]
    [DataRow("1920 x 1080")]
    [DataRow("99999999999x1080")]
    [DataRow("1920x99999999999")]
    [DataRow("")]
    public void A_token_that_is_not_a_size_is_refused(string token) => Assert.IsNull(PixelSize.Parse(token));

    [TestMethod]
    public void A_missing_size_token_is_refused() => Assert.IsNull(PixelSize.Parse(null));

    [TestMethod]
    public void A_size_is_written_as_it_is_read() => Assert.AreEqual("1920x1080", new PixelSize(1920, 1080).ToString());
}
