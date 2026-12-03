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
        return match.Success
            && int.TryParse(match.Groups["width"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int width)
            && int.TryParse(match.Groups["height"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int height)
            ? new PixelSize(width, height)
            : null;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}");

    [GeneratedRegex(@"^(?<width>\d+)[xX](?<height>\d+)$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Spelled();
}
