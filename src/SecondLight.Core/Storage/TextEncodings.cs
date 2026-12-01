using System.Text;

namespace SecondLight.Core.Storage;

/// <summary>
/// The encoding of a text file the tool reads and may write back: config and ini files players and games write in any of them.
/// </summary>
internal static class TextEncodings
{
    // A NUL within the first bytes gives away UTF-16 without a mark; no text file in a single-byte encoding holds one.
    private const int NulProbe = 256;

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UnicodeEncoding _utf16 = new(bigEndian: false, byteOrderMark: false);
    private static readonly UnicodeEncoding _utf16BigEndian = new(bigEndian: true, byteOrderMark: false);

    // Each encoding as a decoder that throws where it would substitute: one taken only for bytes it reads whole writes them
    // back the same.
    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding _strictUtf16 = new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding _strictUtf16BigEndian = new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);

    /// <summary>UTF-8 without a mark, for a new file.</summary>
    public static Encoding NewFile => _utf8;

    /// <summary>
    /// The encoding <paramref name="bytes"/> are in, and the length of their byte-order mark: UTF-8 or UTF-16 by its mark; UTF-16
    /// without one when an early NUL gives it away; UTF-8 without a mark; each only when the bytes decode in it whole, else
    /// Latin-1, which maps each byte to one character, any mark kept. Text read in the encoding found is written back byte
    /// for byte; the encodings write no mark of their own.
    /// </summary>
    public static (Encoding Encoding, int Mark) Detect(ReadOnlySpan<byte> bytes)
    {
        (Encoding encoding, Encoding strict, int mark)? marked = bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => (_utf8, _strictUtf8, 3),
            [0xFF, 0xFE, ..] => (_utf16, _strictUtf16, 2),
            [0xFE, 0xFF, ..] => (_utf16BigEndian, _strictUtf16BigEndian, 2),
            _ => null,
        };
        if (marked is { } known)
        {
            return (Decodes(known.strict, bytes[known.mark..]) ? known.encoding : Encoding.Latin1, known.mark);
        }

        if (bytes[..Math.Min(bytes.Length, NulProbe)].Contains((byte)0) && Decodes(_strictUtf16, bytes))
        {
            return (_utf16, 0);
        }

        return (Decodes(_strictUtf8, bytes) ? _utf8 : Encoding.Latin1, 0);
    }

    /// <summary><paramref name="bytes"/> as text in the encoding <see cref="Detect"/> finds, their mark left out.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        (Encoding encoding, int mark) = Detect(bytes);
        return encoding.GetString(bytes[mark..]);
    }

    // Whether strict reads bytes whole: no partial code unit, nothing it would substitute.
    private static bool Decodes(Encoding strict, ReadOnlySpan<byte> bytes)
    {
        try
        {
            _ = strict.GetCharCount(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
