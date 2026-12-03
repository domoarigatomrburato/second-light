using System.Text;
using System.Text.RegularExpressions;
using SecondLight.Core.Platform;

namespace SecondLight.Core.Diagnosis.Evidence;

/// <summary>What reading a log's or a config's file found.</summary>
internal enum LogState
{
    /// <summary>There is no such file: the log was never written, or was removed.</summary>
    Missing,

    /// <summary>The file is there and could not be opened or read (held, refused, not a file): never the same as an empty log.</summary>
    Unreadable,

    Read,
}

/// <summary>
/// A log as read (diagnosis.md, "Every log and file the tool reads"): its text, decoded as UTF-8 with replacement (the add-ons
/// write other code pages) with the carriage returns at line ends dropped, the file's last write time, and whether the cap cut it. Logs are read from
/// their end: only the last launch describes what the person just saw.
/// </summary>
internal sealed partial class LogText
{
    /// <summary>The bridge log's head: its <c>attached.</c> line is the first line.</summary>
    public const int BridgeHead = 64 * 1024;

    /// <summary>The bridge log's tail: its frames and its stop are at the end.</summary>
    public const int BridgeTail = 1_000_000;

    private const string JoinLine = "\n...\n";

    private LogText(LogState state, string text, DateTimeOffset? lastWrite, bool cut)
    {
        State = state;
        Text = text;
        LastWrite = lastWrite;
        Cut = cut;
    }

    public LogState State { get; }

    /// <summary>The text read; empty unless <see cref="State"/> is <see cref="LogState.Read"/>.</summary>
    public string Text { get; }

    /// <summary>The file's last write time; null unless <see cref="State"/> is <see cref="LogState.Read"/>.</summary>
    public DateTimeOffset? LastWrite { get; }

    /// <summary>Whether the file held more than the cap, so the text starts (or, for the bridge, jumps) inside it.</summary>
    public bool Cut { get; }

    /// <summary>A log with no file.</summary>
    public static LogText Absent { get; } = new(LogState.Missing, string.Empty, null, cut: false);

    /// <summary>A log whose file could not be read.</summary>
    public static LogText Refused { get; } = new(LogState.Unreadable, string.Empty, null, cut: false);

    /// <summary>A log read from <paramref name="text"/> written at <paramref name="lastWrite"/>, as a test or a caller that holds the text has it.</summary>
    public static LogText Of(string text, DateTimeOffset lastWrite, bool cut = false) => new(LogState.Read, Normalise(text), lastWrite, cut);

    /// <summary>The last <paramref name="cap"/> bytes of the file at <paramref name="path"/>, or all of it when it is smaller; the line the cap cut is kept as far as it goes.</summary>
    public static LogText Read(string path, int cap) => Read(path, head: 0, cap);

    /// <summary>
    /// The bridge log: the whole file, or when it holds more than <see cref="BridgeHead"/> + <see cref="BridgeTail"/> bytes its first
    /// <see cref="BridgeHead"/> and its last <see cref="BridgeTail"/>, each without its cut line, joined by a line of <c>...</c>.
    /// </summary>
    public static LogText ReadBridge(string path) => Read(path, BridgeHead, BridgeTail);

    private static LogText Read(string path, int head, int tail)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            DateTimeOffset lastWrite = File.GetLastWriteTimeUtc(stream.SafeFileHandle);
            long length = stream.Length;
            if (length <= (long)head + tail)
            {
                return new LogText(LogState.Read, Normalise(Decode(Bytes(stream, 0, (int)length))), lastWrite, cut: false);
            }

            string last = Normalise(Decode(Bytes(stream, length - tail, tail)));
            if (head == 0)
            {
                return new LogText(LogState.Read, last, lastWrite, cut: true);
            }

            string first = Normalise(Decode(Bytes(stream, 0, head)));
            return new LogText(LogState.Read, first[..Math.Max(first.LastIndexOf('\n', StringComparison.Ordinal), 0)] + JoinLine + last[(last.IndexOf('\n', StringComparison.Ordinal) + 1)..], lastWrite, cut: true);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return Absent;
        }
        catch (Exception e) when (DrivePaths.IsNotThere(e))
        {
            return Refused;
        }
    }

    // The count bytes from offset on, fewer when the file shrank under the read.
    private static byte[] Bytes(FileStream stream, long offset, int count)
    {
        _ = stream.Seek(offset, SeekOrigin.Begin);
        byte[] bytes = new byte[count];
        int read = stream.ReadAtLeast(bytes, count, throwOnEndOfStream: false);
        return read == count ? bytes : bytes[..read];
    }

    private static string Decode(byte[] bytes) => Encoding.UTF8.GetString(bytes).TrimStart('﻿');

    private static string Normalise(string text) => LineEndCarriageReturns().Replace(text, "");

    // A text-mode C runtime writes "\r\n" as "\r\r\n", so a line can end in more than one.
    [GeneratedRegex(@"\r+(?=\n|\z)", RegexOptions.CultureInvariant)]
    private static partial Regex LineEndCarriageReturns();
}
