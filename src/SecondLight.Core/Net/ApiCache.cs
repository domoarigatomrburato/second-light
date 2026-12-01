using System.Text.Json;
using Microsoft.Extensions.Logging;
using SecondLight.Core.Storage;

namespace SecondLight.Core.Net;

/// <summary>API answers kept under <c>&lt;cache&gt;/api/&lt;key&gt;.json</c>, written atomically.</summary>
/// <param name="cacheRoot">The cache's folder.</param>
/// <param name="maxTextBytes">The largest text answer the client takes, which bounds what is kept.</param>
/// <param name="time">The clock the writes' retries run on.</param>
/// <param name="logger">Where an answer that could not be kept is said.</param>
internal sealed partial class ApiCache(string cacheRoot, long maxTextBytes, TimeProvider time, ILogger logger)
{
    // A kept answer is its body as a JSON string, each byte escaped to at most six (\uXXXX), plus its URL and time; a larger
    // file was not written here, so it is no answer, and costs only the next request.
    private readonly long _maxBytes = (maxTextBytes * 6) + (64 * 1024);

    private readonly string _folder = Path.Combine(cacheRoot, "api");

    /// <summary>The kept answer for a URL; a missing, unreadable, too large or malformed file is no answer.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<CachedText?> ReadAsync(Uri url, CancellationToken cancellationToken)
    {
        CachedText? entry = await UntrustedJson.ReadAsync(PathFor(url), _maxBytes, NetJsonContext.Default.CachedText, cancellationToken);
        return entry?.Url == url.AbsoluteUri ? entry : null;
    }

    /// <summary>
    /// Keeps an answer. A cache that cannot be written only costs the next request, so a failure
    /// is logged and the answer stays good.
    /// </summary>
    public async Task KeepAsync(Uri url, CachedText entry, CancellationToken cancellationToken)
    {
        try
        {
            await AtomicFile.WriteAsync(PathFor(url), (file, token) => JsonSerializer.SerializeAsync(file, entry, NetJsonContext.Default.CachedText, token), check: null, time, cancellationToken);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                // The query can carry tokens, so only the host and path are logged.
                LogNotKept(logger, url.Host, url.AbsolutePath, failure.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The answer from {Host} for {Path} could not be kept in the cache ({Reason})")]
    private static partial void LogNotKept(ILogger logger, string host, string path, string reason);

    private string PathFor(Uri url) => Path.Combine(_folder, CacheKeys.Api(url) + ".json");
}

internal sealed record CachedText(string Url, DateTimeOffset FetchedAt, string Body);
