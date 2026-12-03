using System.Globalization;
using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>
/// The clocks the logs stamp their lines with, read as a time of day: ReShade's <c>hh:mm:ss:mmm [pid]</c>, the feed's, the bridge's
/// and the helper's <c>hh:mm:ss.fff</c>, and the bracketed <c>[hh:mm:ss.ffffff]</c> OptiScaler and the Remix runtime write. A
/// stamp carries no date, so every comparison goes modulo 24 hours: a log that runs past midnight stays in order.
/// </summary>
internal static partial class LogClock
{
    private static readonly TimeSpan _day = TimeSpan.FromHours(24);

    /// <summary>The time of day <paramref name="line"/> starts with, or null when it has no stamp or the stamp is not a time.</summary>
    public static TimeSpan? Stamp(string line)
    {
        Match match = Stamped().Match(line);
        if (!match.Success)
        {
            return null;
        }

        int hours = Number(match, "hours");
        int minutes = Number(match, "minutes");
        int seconds = Number(match, "seconds");
        string fraction = match.Groups["fraction"].Value;
        if (hours > 23 || minutes > 59 || seconds > 59)
        {
            return null;
        }

        return new TimeSpan(hours, minutes, seconds) + TimeSpan.FromTicks(Number(match, "fraction") * (TimeSpan.TicksPerSecond / (long)Math.Pow(10, fraction.Length)));
    }

    /// <summary>The time from <paramref name="from"/> to <paramref name="to"/>, from 0 to just under 24 hours: past midnight when <paramref name="to"/> is the smaller.</summary>
    public static TimeSpan Span(TimeSpan from, TimeSpan to) => Mod(to - from, _day);

    /// <summary>
    /// How far <paramref name="a"/> lies after <paramref name="b"/> (negative: before it), the nearer way round the clock, from
    /// -12 up to just under 12 hours.
    /// </summary>
    public static TimeSpan Offset(TimeSpan a, TimeSpan b) => Mod(a - b + (_day / 2), _day) - (_day / 2);

    /// <summary>Whether <paramref name="a"/> lies between <paramref name="before"/> before and <paramref name="after"/> after <paramref name="b"/>, ends included, across midnight.</summary>
    public static bool Tied(TimeSpan a, TimeSpan b, TimeSpan before, TimeSpan after)
    {
        TimeSpan offset = Offset(a, b);
        return offset >= -before && offset <= after;
    }

    private static TimeSpan Mod(TimeSpan value, TimeSpan size) => TimeSpan.FromTicks(((value.Ticks % size.Ticks) + size.Ticks) % size.Ticks);

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\[?(?<hours>\d\d):(?<minutes>\d\d):(?<seconds>\d\d)[.:](?<fraction>\d{3,6})(?!\d)", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Stamped();
}
