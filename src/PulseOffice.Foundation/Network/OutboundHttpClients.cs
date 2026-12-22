using System.Net;
using System.Net.Sockets;

namespace PulseOffice.Foundation.Network;

public enum OutboundAudience
{
    DocumentContent,
    UserChosen,
    ApplicationUpdate,
}

public interface IOutboundHttpClients
{
    HttpClient Create(OutboundAudience audience, TimeSpan timeout);
}

public interface ISystemProxy
{
    IWebProxy? Proxy { get; }
}

public sealed class SystemProxy : ISystemProxy
{
    public IWebProxy? Proxy => HttpClient.DefaultProxy;
}

public sealed class DirectConnection : ISystemProxy
{
    public IWebProxy? Proxy => null;
}

public sealed class OutboundHttpClients(IAddressClassifier classifier, ISystemProxy system) : IOutboundHttpClients
{
    private const int MaximumRedirections = 5;

    public HttpClient Create(OutboundAudience audience, TimeSpan timeout)
    {
        IDestinationPolicy policy = audience == OutboundAudience.UserChosen
            ? new UserChosenDestinationPolicy(classifier)
            : new PublicInternetPolicy(classifier);
        var proxy = system.Proxy;
        var handler = new SocketsHttpHandler
        {
            UseProxy = proxy is not null,
            Proxy = proxy,
            DefaultProxyCredentials = proxy is null ? null : CredentialCache.DefaultCredentials,
            UseCookies = false,
            Credentials = null,
            PreAuthenticate = false,
            AllowAutoRedirect = false,
            ConnectTimeout = timeout,
            ConnectCallback = (context, ct) => ConnectAsync(policy, proxy, context, ct),
        };
        var guarded = new ProxiedDestinationHandler(policy, proxy, MaximumRedirections) { InnerHandler = handler };
        return new HttpClient(guarded, disposeHandler: true) { Timeout = timeout };
    }

    private async ValueTask<Stream> ConnectAsync(IDestinationPolicy policy, IWebProxy? proxy, SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var endpoint = context.DnsEndPoint;
        var toProxy = ProxiedDestinationHandler.ProxyOf(proxy, context.InitialRequestMessage.RequestUri) is { } chosen
            && string.Equals(chosen.Host, endpoint.Host, StringComparison.OrdinalIgnoreCase) && chosen.Port == endpoint.Port;
        var addresses = IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(endpoint.Host, ct).ConfigureAwait(false);
        var permitted = toProxy ? addresses : addresses.Where(policy.Permits).ToArray();
        if (permitted.Length == 0) throw new DestinationRefusedException(endpoint.Host);

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(permitted, endpoint.Port, ct).ConfigureAwait(false);
            if (!toProxy && (socket.RemoteEndPoint is not IPEndPoint connected || !policy.Permits(connected.Address)))
                throw new DestinationRefusedException(endpoint.Host);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

public sealed class ProxiedDestinationHandler(IDestinationPolicy policy, IWebProxy? proxy, int maximumRedirections) : DelegatingHandler
{
    public static Uri? ProxyOf(IWebProxy? proxy, Uri? destination) =>
        proxy is null || destination is null || proxy.IsBypassed(destination) || proxy.GetProxy(destination) is not { } chosen || chosen == destination
            ? null
            : chosen;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        for (var redirections = 0; ; redirections++)
        {
            await EnsurePermittedAsync(request.RequestUri, cancellationToken).ConfigureAwait(false);
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (redirections >= maximumRedirections || Redirected(request, response) is not { } next) return response;
            response.Dispose();
            request = next;
        }
    }

    private async Task EnsurePermittedAsync(Uri? destination, CancellationToken ct)
    {
        if (destination is null || ProxyOf(proxy, destination) is null) return;
        var addresses = IPAddress.TryParse(destination.Host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(destination.Host, ct).ConfigureAwait(false);
        if (addresses.Length == 0 || !addresses.All(policy.Permits))
            throw new HttpRequestException($"The destination '{destination.Host}' is not allowed for this request.", new DestinationRefusedException(destination.Host));
    }

    private static HttpRequestMessage? Redirected(HttpRequestMessage request, HttpResponseMessage response)
    {
        if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location) return null;
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head) return null;
        var target = location.IsAbsoluteUri ? location : new Uri(request.RequestUri!, location);
        if (target.Scheme is not ("http" or "https")) return null;
        if (request.RequestUri?.Scheme == "https" && target.Scheme == "http") return null;
        var next = new HttpRequestMessage(request.Method, target) { Version = request.Version, VersionPolicy = request.VersionPolicy };
        foreach (var header in request.Headers.Where(header => header.Key != "Authorization"))
            next.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return next;
    }
}
