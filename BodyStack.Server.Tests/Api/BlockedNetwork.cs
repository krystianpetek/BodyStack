using System.Collections.Concurrent;
using System.Net;

namespace BodyStack.Server.Tests.Api;

/// <summary>Stands between the app and the internet: writes down every call and refuses it.</summary>
public sealed class BlockedNetwork
{
    public ConcurrentQueue<string> Calls { get; } = new();

    public DelegatingHandler CreateHandler() => new Handler(this);

    private sealed class Handler(BlockedNetwork network) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            network.Calls.Enqueue($"{request.Method} {request.RequestUri}");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }
    }
}
