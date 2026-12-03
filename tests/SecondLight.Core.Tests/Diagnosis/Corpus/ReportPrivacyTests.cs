using System.Text.RegularExpressions;

namespace SecondLight.Core.Tests.Diagnosis.Corpus;

/// <summary>
/// The corpus is published with the code, so no report carries what a posted report must not (diagnosis.md, "Privacy"):
/// a profile path naming anyone but <c>&lt;user&gt;</c>, a network share's host, a Steam account id.
/// </summary>
[TestClass]
public sealed partial class ReportPrivacyTests
{
    public static IEnumerable<object[]> Reports() => ReportCorpus.Reports();

    [TestMethod]
    public void The_corpus_holds_every_report() => Assert.HasCount(184, ReportCorpus.Reports());

    [TestMethod]
    [DynamicData(nameof(Reports))]
    public void A_report_names_no_account_no_share_host_and_no_steam_id(string name)
    {
        string report = ReportCorpus.Report(name);

        string[] leaks =
        [
            .. ProfilePath().Matches(report).Where(match => match.Groups["name"].Value != "<user>").Select(match => match.Value),
            .. ShareHost().Matches(report).Where(match => match.Groups["host"].Value != "<host>").Select(match => match.Value),
            .. SteamId().Matches(report).Select(match => match.Value),
        ];

        Assert.IsEmpty(leaks, $"report {name} leaks: {string.Join(", ", leaks)}");
    }

    [TestMethod]
    [DataRow(@"C:\Users\Said_\AppData\x.zip")]
    [DataRow(@"'C:\\Users\\Said_\\AppData'")]
    [DataRow("/Users/said/Library/x")]
    [DataRow(@"open \\nas\games\x.exe")]
    [DataRow(@"D:\Steam\userdata\12345678\config")]
    public void The_scan_finds_each_kind_of_leak(string text) =>
        Assert.IsTrue(ProfilePath().IsMatch(text) || ShareHost().IsMatch(text) || SteamId().IsMatch(text), text);

    [TestMethod]
    [DataRow(@"C:\Users\<user>\AppData\x.zip")]
    [DataRow(@"open \\<host>\games\x.exe")]
    [DataRow(@"'D:\\Games\\Street Fighter 6'")]
    [DataRow(@"'C:\\Users\\<user>\\AppData'")]
    public void The_scan_passes_redacted_text(string text)
    {
        bool profile = ProfilePath().Matches(text).Any(match => match.Groups["name"].Value != "<user>");
        bool share = ShareHost().Matches(text).Any(match => match.Groups["host"].Value != "<host>");
        Assert.IsFalse(profile || share || SteamId().IsMatch(text), text);
    }

    // A path segment after Users, in either slash style, doubled as a Python repr doubles them.
    [GeneratedRegex(@"[\\/]+Users[\\/]+(?<name>[^\\/\s'""`]+)[\\/]", RegexOptions.IgnoreCase)]
    private static partial Regex ProfilePath();

    // \\host\ starting a path (after a space, a quote or a bracket): not the doubled separator inside a repr ('C:\\Users').
    [GeneratedRegex(@"(?<=^|[\s'""`(=])\\\\(?<host>[^\\\s'""`]+)\\", RegexOptions.Multiline)]
    private static partial Regex ShareHost();

    [GeneratedRegex(@"userdata[\\/]+\d+", RegexOptions.IgnoreCase)]
    private static partial Regex SteamId();
}
