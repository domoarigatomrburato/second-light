using SecondLight.Core.Storage;

namespace SecondLight.Core.Net;

/// <summary>
/// Fetches a download into <c>&lt;entry&gt;.part</c>, checks it, and moves it into place. Any failure,
/// refusal or cancellation removes the <c>.part</c>. A rename or delete another program holds for a moment is tried again.
/// </summary>
internal sealed class PartDownload(NetClient client, Verifier verifier, TimeProvider time)
{
    public static string PartOf(string entry) => entry + ".part";

    public async Task<CachedFile> FetchAsync(Download download, FileRequest? options, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        string part = PartOf(download.Entry);
        await HeldFileRetry.DeleteAsync(part, time, cancellationToken);
        try
        {
            long size = await client.StreamToAsync(download.Url, download.Hosts, PartStream.Opener(part), options, progress, cancellationToken);
            await verifier.CheckAsync(part, download.FileName, download.Url.Host, download.Expected, cancellationToken);
            PartStream.FlushToDisk(part);
            await HeldFileRetry.RetryWhileHeldAsync(() => File.Move(part, download.Entry), time, cancellationToken);
            return new(download.Entry, size, download.Expected);
        }
        catch
        {
            await HeldFileRetry.DeleteAsync(part, time, CancellationToken.None);
            throw;
        }
    }
}

internal sealed record Download(Uri Url, HostAllowlist Hosts, string FileName, string Entry, Verification Expected);
