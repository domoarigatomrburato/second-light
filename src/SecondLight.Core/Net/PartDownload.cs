using SecondLight.Core.Archives;

namespace SecondLight.Core.Net;

/// <summary>
/// Fetches a download into <c>&lt;entry&gt;.part</c>, checks it, and moves it into place. Any failure,
/// refusal or cancellation removes the <c>.part</c>. A rename or delete another program holds for a moment is tried again.
/// </summary>
internal sealed class PartDownload(NetClient client, Verifier verifier, TimeProvider time)
{
    public static string PartOf(string entry) => PartDestination.PathFor(entry);

    public async Task<CachedFile> FetchAsync(Download download, FileRequest? options, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var part = PartDestination.ForFile(download.Entry, time);
        await part.DiscardAsync(cancellationToken);
        try
        {
            using PartFile file = new(part.Path);
            long size = await client.StreamToAsync(download.Url, download.Hosts, offset => file.OpenAsync(offset, cancellationToken), options, progress, cancellationToken);
            await verifier.CheckAsync(part.Path, download.FileName, download.Url.Host, download.Expected, file.Sha256, cancellationToken);
            file.FlushToDisk();
            await part.CommitAsync(cancellationToken);
            return new(download.Entry, size, download.Expected);
        }
        catch
        {
            await part.DiscardAsync(CancellationToken.None);
            throw;
        }
    }
}

internal sealed record Download(Uri Url, HostAllowlist Hosts, string FileName, string Entry, Verification Expected);
