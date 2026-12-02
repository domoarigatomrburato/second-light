using System.Net;
using SecondLight.Core.Components.Catalog;
using SecondLight.Core.Tests.Components.Mirror;
using SecondLight.Core.Tests.Games;
using SecondLight.Core.Tests.Install.Plans;
using SecondLight.Core.Tests.Net;

namespace SecondLight.Core.Tests.DlssUpdates;

/// <summary>NVIDIA's servers as an update bed answers them: the tag redirect, reachable or not, and the raw runtimes at each tag.</summary>
internal sealed class NvidiaPublisher
{
    private readonly Dictionary<string, (byte[] Bytes, long? Declared)> _files = [];

    /// <param name="time">The server's clock.</param>
    public NvidiaPublisher(TimeProvider time)
    {
        Server = new(time);
        _ = Server.On(MirrorBed.NvidiaLatest, (_, _) => Offline
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException(HttpRequestError.ConnectionError, "No route to host"))
            : Task.FromResult(Server.Respond(HttpStatusCode.Found, [], null, ("Location", $"https://github.com/{ComponentRepositories.Nvidia}/releases/tag/{CurrentTag}"))));
    }

    public FakeServer Server { get; }

    /// <summary>Whether NVIDIA's redirect cannot be reached.</summary>
    public bool Offline { get; set; }

    /// <summary>The tag NVIDIA's redirect names now.</summary>
    public string CurrentTag { get; private set; } = UpdateBed.Tag;

    /// <summary>Told the URL of each request for one of NVIDIA's raw runtimes, before it is answered.</summary>
    public Action<string>? Fetching { get; set; }

    /// <summary>The requests NVIDIA's runtimes at <see cref="UpdateBed.Tag"/> received.</summary>
    public int RawRequests => Server.RawRequests(UpdateBed.Tag);

    /// <summary>NVIDIA's three runtimes at <paramref name="tag"/>, stamped with these versions; the redirect names it.</summary>
    public NvidiaPublisher Published(string tag, string dlss, string dlssg, string dlssd)
    {
        CurrentTag = tag;
        NvidiaServing.Runtimes(tag, dlss + ".0", dlssg + ".0", dlssd + ".0", (url, bytes) => ServeAt(url, bytes, null));
        return this;
    }

    /// <summary>NVIDIA's <paramref name="file"/> at <paramref name="tag"/> served as <paramref name="bytes"/> from now on, declared <paramref name="declared"/> bytes long.</summary>
    public NvidiaPublisher Serve(string file, byte[] bytes, string tag = UpdateBed.Tag, long? declared = null)
    {
        ServeAt(GatherFiles.NvidiaRaw(file, tag), bytes, declared);
        return this;
    }

    // The file at url served as bytes from now on, declared that long.
    private void ServeAt(string url, byte[] bytes, long? declared)
    {
        if (!_files.ContainsKey(url))
        {
            _ = Server.On(url, _ =>
            {
                Fetching?.Invoke(url);
                (byte[] body, long? length) = _files[url];
                return Server.Respond(HttpStatusCode.OK, body, length);
            });
        }

        _files[url] = (bytes, declared);
    }

    /// <summary>A handler sending NVIDIA's requests here and the rest to <paramref name="components"/>' server; neither is disposed with it.</summary>
    public HttpMessageHandler Apart(ServiceBed components) => new NvidiaApart(Server, components);

    private sealed class NvidiaApart(FakeServer nvidia, ServiceBed components) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri url = request.RequestUri!;
            bool isNvidia = url.AbsoluteUri == MirrorBed.NvidiaLatest
                || (url.Host == "raw.githubusercontent.com" && url.AbsolutePath.StartsWith("/" + ComponentRepositories.Nvidia + "/", StringComparison.Ordinal));
            using HttpMessageInvoker invoker = new(isNvidia ? nvidia : components.Gather.Components.Server, disposeHandler: false);
            return await invoker.SendAsync(request, cancellationToken);
        }
    }
}
