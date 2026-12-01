using System.Globalization;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SecondLight.Core.Tests.TestBeds;

/// <summary>
/// A folder's files held in memory, bytes, last write times and attributes, so a bed copied once per crash point writes each
/// copy without reading the folder again: on Windows every file opened costs a scan.
/// </summary>
internal sealed class TreeImage
{
    // What a new file gets anyway: only the other attributes are set on a copy.
    private const FileAttributes Given = FileAttributes.Normal | FileAttributes.Archive;

    private readonly string _listing;
    private readonly string[] _folders;
    private readonly (string Path, byte[] Bytes, DateTime Written, FileAttributes Attributes)[] _files;

    private TreeImage(string root, string listing)
    {
        _listing = listing;
        _folders = [.. Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).Select(folder => Path.GetRelativePath(root, folder))];
        _files = [.. new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories)
            .Select(file => (Path.GetRelativePath(root, file.FullName), File.ReadAllBytes(file.FullName), file.LastWriteTimeUtc, file.Attributes))];
    }

    /// <summary>
    /// The image of the folder at <paramref name="root"/>: <paramref name="kept"/> while the folder lists the same entries with the
    /// same sizes, times and attributes, else read anew.
    /// </summary>
    public static TreeImage Of(string root, TreeImage? kept)
    {
        string listing = Listing(root);
        return kept?._listing == listing ? kept : new(root, listing);
    }

    /// <summary>Writes the image's folders and files below <paramref name="root"/>, which holds none of them yet.</summary>
    public void WriteTo(string root)
    {
        foreach (string folder in _folders)
        {
            _ = Directory.CreateDirectory(Path.Join(root, folder));
        }

        foreach ((string relative, byte[] bytes, DateTime written, FileAttributes attributes) in _files)
        {
            string path = Path.Join(root, relative);
            using (SafeFileHandle file = File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write))
            {
                RandomAccess.Write(file, bytes, 0);
                File.SetLastWriteTimeUtc(file, written);
            }

            if ((attributes & ~Given) != 0)
            {
                File.SetAttributes(path, attributes);
            }
        }
    }

    private static string Listing(string root)
    {
        StringBuilder listing = new();
        foreach (FileSystemInfo entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.AllDirectories).OrderBy(entry => entry.FullName, StringComparer.Ordinal))
        {
            _ = listing.Append(CultureInfo.InvariantCulture, $"{entry.FullName}|{(entry as FileInfo)?.Length}|{entry.LastWriteTimeUtc.Ticks}|{entry.Attributes}\n");
        }

        return listing.ToString();
    }
}
