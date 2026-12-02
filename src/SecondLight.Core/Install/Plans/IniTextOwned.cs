using SecondLight.Core.Records;

namespace SecondLight.Core.Install.Plans;

/// <summary>
/// One key of a config file the person owns (an <c>rtx.conf</c>, an emulator's settings) set and put back, by remix.md's
/// "Editing it" and install.md's "Emulator config edits": the key's first line rewritten in place (later lines for it
/// dropped), else one line added to its section (the section appended when absent); every other line kept byte for byte.
/// </summary>
internal sealed partial class IniText
{
    /// <summary>Whether the file's last line ends with a line ending; false for an empty file.</summary>
    public bool EndsWithNewline => _lines.Count > 0 && _lines[^1].Ending.Length > 0;

    /// <summary>
    /// A config file the person owns, whose bytes are <paramref name="bytes"/>: as <see cref="Parse(ReadOnlyMemory{byte}?)"/>,
    /// but a line added to a file with no line ending yet ends in a line feed.
    /// </summary>
    public static IniText ParseOwned(ReadOnlyMemory<byte> bytes) => Parse(bytes, "\n");

    /// <summary>
    /// Sets <paramref name="key"/> in <paramref name="section"/> (null: a file without sections, or the lines before the first
    /// header) to <paramref name="value"/>, and says what was there, for <paramref name="file"/>'s record.
    /// </summary>
    /// <returns>The edit to record; null when the key already holds the value once, and nothing changed.</returns>
    public ConfigEdit? SetOwned(string file, string? section, string key, string value)
    {
        bool ended = EndsWithNewline;
        List<int> at = KeyLines(section, key);
        if (at is [int only] && Same(ValueOf(_lines[only].Text), value))
        {
            return null;
        }

        if (at.Count > 0)
        {
            int first = at[0];
            string original = _lines[first].Text;
            DroppedLine[] dropped = [.. at.Skip(1).Select(line => new DroppedLine(line - first, _lines[line].Text, _lines[line].Ending))];
            _lines[first] = _lines[first] with { Text = WithValue(original, value) };
            foreach (int line in at.Skip(1).Reverse())
            {
                _lines.RemoveAt(line);
            }

            return new(file, section, key, original, false, false, value, ended) { DroppedLines = dropped };
        }

        bool sectionAdded = section is not null && Header(section) is null;
        AddOwned(section, sectionAdded, $"{key} = {value}");
        return new(file, section, key, null, sectionAdded, true, value, ended);
    }

    /// <summary>
    /// Puts back what <paramref name="edit"/> changed, while the key still holds the value it wrote: the original line and the
    /// lines it dropped, or no line where it added one (and the section, when it added it and nothing else is in it), and the
    /// final newline as it was. A key the person changed since is theirs, and stays.
    /// </summary>
    /// <returns>Whether anything was put back.</returns>
    public bool Restore(ConfigEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (!RestoreOne(edit))
        {
            return false;
        }

        _ = edit.Earlier is { } earlier && Restore(earlier);
        return true;
    }

    // The edit put back on its own, its earlier ones left.
    private bool RestoreOne(ConfigEdit edit)
    {
        if (KeyLines(edit.Section, edit.Key) is not [int first, ..] || !Same(ValueOf(_lines[first].Text), edit.Value))
        {
            return false;
        }

        if (edit.OriginalLine is { } original)
        {
            _lines[first] = _lines[first] with { Text = original };
            foreach (DroppedLine dropped in edit.DroppedLines.OrderBy(line => line.After))
            {
                InsertAt(Math.Min(first + dropped.After, _lines.Count), dropped.Text, dropped.Ending);
            }

            return true;
        }

        // A line added at the end of a file without a final newline gave it one, taken back while nothing came after.
        bool last = first == _lines.Count - 1;
        _lines.RemoveAt(first);
        RemoveAddedSection(edit);
        if (last && !edit.EndedWithNewline && EndsWithNewline)
        {
            _lines[^1] = _lines[^1] with { Ending = "" };
        }

        return true;
    }

    // A key added: at the end of its section, or under a new header at the file's end, with no blank line before it, so
    // putting it back leaves the file as it was.
    private void AddOwned(string? section, bool sectionAdded, string line)
    {
        if (sectionAdded)
        {
            InsertAt(_lines.Count, $"[{section}]");
            InsertAt(_lines.Count, line);
            return;
        }

        (int start, int end) = Body(section)!.Value;
        InsertInBody(start, end, line);
    }

    // The header the edit added, once its section holds nothing but blank lines.
    private void RemoveAddedSection(ConfigEdit edit)
    {
        if (edit is { SectionAdded: true, Section: { } section } && Header(section) is { } header
            && _lines.Skip(header + 1).Take(SectionEnd(header) - header - 1).All(line => line.Text.Trim().Length == 0))
        {
            _lines.RemoveAt(header);
        }
    }

    // The line with its value replaced, its key and the spacing around '=' kept.
    private static string WithValue(string line, string value)
    {
        int equals = line.IndexOf('=', StringComparison.Ordinal);
        string rest = line[(equals + 1)..];
        return line[..(equals + 1)] + rest[..(rest.Length - rest.TrimStart().Length)] + value;
    }

    private static string ValueOf(string line) => line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim();

    private static bool Same(string written, string value) => string.Equals(written, value.Trim(), StringComparison.Ordinal);
}
