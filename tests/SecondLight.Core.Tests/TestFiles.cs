using System.Text;

namespace SecondLight.Core.Tests;

/// <summary>Files written the way an earlier run or another process would, creating their folders.</summary>
internal static class TestFiles
{
    /// <summary>A leftover temporary name as the atomic write gives one, after the target's own name.</summary>
    public const string TemporarySuffix = ".ic-1234-0123abcd.tmp";

    /// <summary>The full path of <paramref name="relative"/> under <paramref name="root"/>, spelled with either slash, in the host's form.</summary>
    public static string Under(string root, string relative) =>
        Path.Join(root, relative.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));

    public static void Plant(string path, byte[] content)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    public static void Plant(string path, string text) => Plant(path, Encoding.UTF8.GetBytes(text));

    /// <summary>Puts a UTF-8 byte order mark in front of a file, as Notepad and some tools save one.</summary>
    public static void AddByteOrderMark(string path) => File.WriteAllBytes(path, [.. Encoding.UTF8.GetPreamble(), .. File.ReadAllBytes(path)]);
}
