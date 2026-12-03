using System.Globalization;
using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The numbers add-on logs print (diagnosis.md, "Every log and file the tool reads"): a C++ add-on takes the machine's locale, so
/// <c>0,75</c> and <c>7.41</c> are alike. Reading never throws: a token that is not a number is null.
/// </summary>
internal static partial class LogNumbers
{
    /// <summary>The number <paramref name="token"/> spells, with a decimal comma or point; null for <c>1.2.3</c>, <c>1e5</c>, an empty token or any other spelling.</summary>
    public static double? Decimal(string? token) =>
        token is not null && Plain().IsMatch(token) && double.TryParse(token.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
            ? value
            : null;

    /// <summary>The whole number <paramref name="token"/> spells in digits; null for a sign, a fraction, an empty token, a count too large or any other spelling.</summary>
    public static long? Whole(string? token) => long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out long value) ? value : null;

    [GeneratedRegex(@"^-?\d+([.,]\d+)?$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Plain();
}
