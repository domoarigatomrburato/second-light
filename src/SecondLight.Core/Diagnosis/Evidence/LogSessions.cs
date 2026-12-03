using System.Text.RegularExpressions;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>A log's last session (diagnosis.md, "Every log and file the tool reads"): logs are appended to run after run.</summary>
internal static class LogSessions
{
    /// <summary>
    /// <paramref name="text"/> from the start of the last line <paramref name="marker"/> matches; the whole text when no line does,
    /// since the cap may have cut the log inside the session, and then the whole tail is the best evidence there is.
    /// </summary>
    public static string Last(string text, Regex marker)
    {
        int last = 0;
        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start, StringComparison.Ordinal);
            int next = end < 0 ? text.Length : end + 1;
            if (marker.IsMatch(Line(text, start, end < 0 ? text.Length : end)))
            {
                last = start;
            }

            start = next;
        }

        return text[last..];
    }

    // The line between start and end, without a carriage return a CRLF left.
    private static ReadOnlySpan<char> Line(string text, int start, int end) =>
        text.AsSpan(start, end > start && text[end - 1] == '\r' ? end - start - 1 : end - start);
}
