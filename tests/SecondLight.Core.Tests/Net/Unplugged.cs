using System.Net.Sockets;

namespace SecondLight.Core.Tests.Net;

/// <summary>A machine with no network: every request fails to connect.</summary>
internal sealed class Unplugged : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new HttpRequestException(HttpRequestError.ConnectionError, "no network", new SocketException((int)SocketError.NetworkUnreachable));
}
