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

    /// <summary>A symbolic link at <paramref name="link"/> to the folder <paramref name="target"/>; the test is inconclusive where the host cannot make one.</summary>
    public static void LinkOrSkip(string link, string target)
    {
        try
        {
            _ = Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            Assert.Inconclusive($"cannot create a symbolic link here: {e.Message}");
        }
    }

    /// <summary>
    /// Makes <paramref name="folder"/>, whose names must be case-sensitive (Linux, a case-sensitive volume or folder); the test
    /// is inconclusive where they are not, as on Windows and macOS by default.
    /// </summary>
    public static void CaseSensitiveOrSkip(string folder)
    {
        string probe = Path.Join(folder, "case-probe");
        _ = Directory.CreateDirectory(probe);
        bool sensitive = !Directory.Exists(Path.Join(folder, "CASE-PROBE"));
        Directory.Delete(probe);
        if (!sensitive)
        {
            Assert.Inconclusive("names here ignore case");
        }
    }

    /// <summary>Puts a UTF-8 byte order mark in front of a file, as Notepad and some tools save one.</summary>
    public static void AddByteOrderMark(string path) => File.WriteAllBytes(path, [.. Encoding.UTF8.GetPreamble(), .. File.ReadAllBytes(path)]);

    /// <summary>Copies the folder <paramref name="from"/>'s folders and files below <paramref name="to"/>, last write times and attributes included.</summary>
    /// <remarks>Windows' copy carries the times and attributes; elsewhere they are set after it.</remarks>
    public static void CopyTree(string from, string to)
    {
        foreach (FileSystemInfo entry in new DirectoryInfo(from).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
        {
            string copy = Path.Join(to, Path.GetRelativePath(from, entry.FullName));
            if (entry is DirectoryInfo)
            {
                _ = Directory.CreateDirectory(copy);
                continue;
            }

            _ = Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(entry.FullName, copy);
            if (!OperatingSystem.IsWindows())
            {
                File.SetLastWriteTimeUtc(copy, entry.LastWriteTimeUtc);
                File.SetAttributes(copy, entry.Attributes);
            }
        }
    }
}
