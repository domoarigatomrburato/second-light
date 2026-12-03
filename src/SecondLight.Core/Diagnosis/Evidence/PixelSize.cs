using System.Globalization;
using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A size in pixels a log prints as <c>WxH</c> (<c>1920x1080</c>).</summary>
internal readonly partial record struct PixelSize(int Width, int Height)
{
    /// <summary>The size <paramref name="token"/> spells; null for anything else, a number too large for a size included.</summary>
    public static PixelSize? Parse(string? token)
    {
        Match match = token is null ? Match.Empty : Spelled().Match(token);
        return match.Success && Side(match, "width") is { } width && Side(match, "height") is { } height ? new PixelSize(width, height) : null;
    }

    private static int? Side(Match match, string group) => LogNumbers.Whole(match.Groups[group].Value) is long side and <= int.MaxValue ? (int)side : null;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}");

    [GeneratedRegex(@"^(?<width>\d+)[xX](?<height>\d+)$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Spelled();
}
