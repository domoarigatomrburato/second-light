using System.Globalization;
using System.Text;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// A config file of <c>key=value</c> lines without sections (<c>dlss5-bridge.cfg</c>, the feeder's <c>dlss5-feed.cfg</c>), which
/// the tool writes whole. Read leniently: any encoding <see cref="TextEncodings"/> finds, any line ending, blank lines, <c>#</c> and <c>;</c>
/// comments and lines without <c>=</c> skipped, spaces around either side dropped, a key repeated keeping its first place and
/// its last value. Keys keep their order; a key set anew goes after them. Written back in the encoding it was read in, with its
/// mark, so a value or a byte outside ASCII comes back as it was (UTF-8 for a new file).
/// </summary>
internal sealed class KeyValueText
{
    private static readonly string[] _lineEnds = ["\r\n", "\r", "\n"];

    private readonly OrderedDictionary<string, string> _keys = [with(StringComparer.Ordinal)];
    private readonly Encoding _encoding;
    private readonly byte[] _mark;

    private KeyValueText(string firstLine, Encoding encoding, byte[] mark)
    {
        FirstLine = firstLine;
        _encoding = encoding;
        _mark = mark;
    }

    /// <summary>The file's first line, trimmed; empty for a new file.</summary>
    public string FirstLine { get; }

    /// <summary>The keys and their values, in order.</summary>
    public IEnumerable<KeyValuePair<string, string>> Keys => _keys;

    /// <summary>The file whose bytes are <paramref name="bytes"/>; a new, empty one when null.</summary>
    public static KeyValueText Parse(ReadOnlyMemory<byte>? bytes)
    {
        byte[] read = bytes?.ToArray() ?? [];
        (Encoding encoding, int mark) = bytes is null ? (TextEncodings.NewFile, 0) : TextEncodings.Detect(read);
        string[] lines = encoding.GetString(read, mark, read.Length - mark).Split(_lineEnds, StringSplitOptions.None);
        KeyValueText text = new(lines[0].Trim(), encoding, read[..mark]);
        foreach (string line in lines.Select(line => line.Trim()))
        {
            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (line.Length > 0 && line[0] is not ('#' or ';') && equals >= 0)
            {
                text.Set(line[..equals].Trim(), line[(equals + 1)..].Trim());
            }
        }

        return text;
    }

    /// <summary>
    /// A number out of a value, whatever locale wrote it: a comma where a full stop belongs is read as one (issue #69: a game
    /// that calls <c>setlocale</c> made an add-on write <c>1,000</c>); null when it is no number.
    /// </summary>
    public static double? Number(string value) =>
        Invariant(value, out double number) || Invariant(value.Replace(',', '.'), out number) ? number : null;

    /// <summary>Whether <paramref name="value"/> is a number only once its comma is read as a full stop: a decimal a locale wrote.</summary>
    public static bool IsCommaDecimal(string value) => !Invariant(value, out _) && Number(value) is not null;

    private static bool Invariant(string value, out double number) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    /// <summary>Sets <paramref name="key"/> where it stands, or after the others.</summary>
    public void Set(string key, string value) => _keys[key] = value;

    /// <summary>Sets <paramref name="key"/> only when the file does not have it: a value already there stays.</summary>
    /// <returns>Whether the key was absent and is now set.</returns>
    public bool SetIfAbsent(string key, string value) => _keys.TryAdd(key, value);

    /// <summary>
    /// A setting the person chooses in the tool: <paramref name="chosen"/> over the file's value; left unchosen,
    /// <paramref name="byDefault"/> is written back where the previous install wrote a choice (<paramref name="chosenBefore"/>),
    /// and the file's value, a hand edit, stays otherwise.
    /// </summary>
    /// <returns>Whether a choice was written.</returns>
    public bool SetChosen(string key, int? chosen, bool chosenBefore, string byDefault)
    {
        if (chosen is { } number)
        {
            Set(key, number.ToString(CultureInfo.InvariantCulture));
            return true;
        }

        if (chosenBefore)
        {
            Set(key, byDefault);
        }

        return false;
    }

    /// <summary>Keeps only the keys <paramref name="keep"/> says yes to.</summary>
    public void Keep(Func<string, string, bool> keep)
    {
        foreach (string key in _keys.Where(pair => !keep(pair.Key, pair.Value)).Select(pair => pair.Key).ToList())
        {
            _ = _keys.Remove(key);
        }
    }

    /// <summary>The file in its own encoding and mark, <paramref name="header"/>'s lines first, one <c>key=value</c> per line, each line ending in a line feed.</summary>
    public byte[] ToBytes(params IEnumerable<string> header) =>
        [.. _mark, .. _encoding.GetBytes(string.Concat(header.Concat(_keys.Select(pair => $"{pair.Key}={pair.Value}")).Select(line => line + "\n")))];
}
