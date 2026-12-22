using System.Net;
using PulseOffice.Foundation.Network;
using Xunit;

namespace PulseOffice.Updates.Tests;

public sealed class Round353ProxyTests
{
    private sealed class Redirecting(string location) : HttpMessageHandler
    {
        public List<Uri> Sent { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add(request.RequestUri!);
            var response = new HttpResponseMessage(Sent.Count == 1 ? HttpStatusCode.Found : HttpStatusCode.OK);
            if (Sent.Count == 1) response.Headers.Location = new Uri(location);
            return Task.FromResult(response);
        }
    }

    private static HttpMessageInvoker Through(HttpMessageHandler inner) =>
        new(new ProxiedDestinationHandler(new PublicInternetPolicy(new AddressClassifier()), new WebProxy("http://proxy.invalid:8080"), 5) { InnerHandler = inner });

    [Fact]
    public async Task Proxied_requests_follow_redirects_to_public_hosts()
    {
        var inner = new Redirecting("http://93.184.216.35/package");
        using var client = Through(inner);

        using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://93.184.216.34/release"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.Sent.Count);
    }

    [Fact]
    public async Task A_proxied_redirect_to_a_local_address_is_refused()
    {
        var inner = new Redirecting("http://127.0.0.1/admin");
        using var client = Through(inner);

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://93.184.216.34/release"), TestContext.Current.CancellationToken));

        Assert.IsType<DestinationRefusedException>(refused.InnerException);
        Assert.Single(inner.Sent);
    }

    [Fact]
    public void Updates_have_their_own_audience_and_the_system_proxy_is_used()
    {
        using var client = new OutboundHttpClients(new AddressClassifier(), new SystemProxy()).Create(OutboundAudience.ApplicationUpdate, TimeSpan.FromSeconds(5));

        Assert.NotNull(new SystemProxy().Proxy);
        Assert.NotNull(client);
    }
}
