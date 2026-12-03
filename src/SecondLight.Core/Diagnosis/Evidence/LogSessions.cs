using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log's last session (diagnosis.md, "Every log and file the tool reads"): logs are appended to run after run.</summary>
internal static class LogSessions
{
    /// <summary>
    /// <paramref name="text"/> from the start of the last line <paramref name="marker"/> matches; the whole text when no line does,
    /// since the cap may have cut the log inside the session, and then the whole tail is the best evidence there is.
    /// </summary>
    public static string Last(string text, Regex marker) => LastOrNull(text, marker) ?? text;

    /// <summary><paramref name="text"/> from the start of the last line <paramref name="marker"/> matches; null when no line does.</summary>
    public static string? LastOrNull(string text, Regex marker)
    {
        int? last = null;
        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start, StringComparison.Ordinal);
            end = end < 0 ? text.Length : end;
            if (marker.IsMatch(text.AsSpan(start, end - start)))
            {
                last = start;
            }

            start = end + 1;
        }

        return last is { } at ? text[at..] : null;
    }
}
