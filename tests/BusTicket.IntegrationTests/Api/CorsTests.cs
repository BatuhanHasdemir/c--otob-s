using BusTicket.IntegrationTests.Infrastructure;

namespace BusTicket.IntegrationTests.Api;

public sealed class CorsTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Preflight_from_configured_web_origin_is_allowed()
    {
        var response = await SendPreflightAsync(BusTicketApiFactory.AllowedWebOrigin);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal(BusTicketApiFactory.AllowedWebOrigin, Assert.Single(values));
    }

    [Fact]
    public async Task Preflight_from_unknown_origin_is_not_allowed()
    {
        var response = await SendPreflightAsync("https://evil.test");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpResponseMessage> SendPreflightAsync(string origin)
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/health");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
