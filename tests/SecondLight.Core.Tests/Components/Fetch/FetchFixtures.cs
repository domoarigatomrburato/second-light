using System.Text;
using SecondLight.Core.Components;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Components.Fetch;
using SecondLight.Core.Components.Sources;
using SecondLight.Core.Net;
using SecondLight.Core.Tests.Archives;
using SecondLight.Core.Tests.Executables;
using SecondLight.Core.Tests.Net;

namespace SecondLight.Core.Tests.Components.Fetch;

/// <summary>Resolved components served from the fake server, and the archives and add-ons they hold.</summary>
internal static class FetchFixtures
{
    public static readonly byte[] Addon64 = new TestPe().ToBytes();

    public static readonly byte[] Addon32 = new TestPe(TestPe.I386).ToBytes();

    public static readonly byte[] NotAnAddon = Encoding.UTF8.GetBytes("MZ but nothing else");

    /// <summary>A file of an archive, holding its own name as text.</summary>
    public static TestMember Text(string name) => TestMember.Text(name, Path.GetFileName(name));

    /// <summary>A component of one download, served from the fake server and checked by its SHA-256.</summary>
    public static ComponentRelease Served(ComponentsBed bed, string id, string fileName, byte[] content, params string[] files)
    {
        string url = ComponentsBed.Download("owner/repo", "v1.0.0", fileName);
        _ = bed.Server.AnswerBytes(url, content);
        return Release(id, [Download(fileName, url, content)], [.. files.Select(file => new ExpectedFile(file))]);
    }

    public static ComponentRelease Release(string id, ComponentDownload[] downloads, ExpectedFile[] files) =>
        new(ComponentCatalog.Of(id), new("v1.0.0"), downloads, files, new(ReleaseOrigin.Api, TimeSpan.Zero));

    public static ComponentDownload Download(string fileName, string url, byte[] content) =>
        new(fileName, new(url), new Sha256Verification(CacheFixtures.DigestOf(content)));

    /// <summary>DXVK <paramref name="version"/>'s archive: every file of its layout under <c>dxvk-&lt;version&gt;/</c>, holding <paramref name="content"/> of its path.</summary>
    public static byte[] DxvkArchive(string version, Func<string, byte[]> content) =>
        Archive(ArchiveFormat.TarGz, [.. ReleaseComponents.DxvkLayout.Select(file => new TestMember($"dxvk-{version}/{file.Path}", content(file.Path)))]);

    /// <summary>An archive of <paramref name="members"/>, as bytes.</summary>
    public static byte[] Archive(ArchiveFormat format, params TestMember[] members)
    {
        string path = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N") + (format == ArchiveFormat.Zip ? ".zip" : ".tar.gz"));
        try
        {
            TestArchives.Write(format, path, members);
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>GITC-Uplift v2.1.0's captured sums file, listing <paramref name="zip"/> under the release's name.</summary>
    public static string UpliftSums(byte[] zip) =>
        ReleaseFixtures.Fixture("gitc-uplift-v2.1.0-SHA256SUMS.txt")
            .Replace("f10f4a6d5f6c1b41b19971172d5b69d26cad5ad70afa1e2c2d433097672d73e9", CacheFixtures.DigestOf(zip), StringComparison.Ordinal);

    /// <summary>GITC-Uplift v2.1.0's zip as published: its add-ons and helper under <c>Addons/</c>, its shaders under <c>Shaders/</c>.</summary>
    public static byte[] UpliftArchive() =>
        Archive(
            ArchiveFormat.Zip,
            Text("Addons/GITC-Uplift/Put nvngx_dlssnr.dll here.txt"),
            new("Addons/gitc-uplift-helper64.exe", Addon64),
            new("Addons/gitc-uplift.addon32", Addon32),
            new("Addons/gitc-uplift.addon64", Addon64),
            Text("Shaders/Uplift.fx"),
            Text("Shaders/UpliftMask.fx"),
            Text("README.md"));

    /// <summary>The path of a fetched file, with '/' between folders.</summary>
    public static string PathOf(FetchedComponent fetched, string file) => fetched.Files[file].Replace('\\', '/');
}
