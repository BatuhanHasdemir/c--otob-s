using System.Net;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

public sealed class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task Auth_endpoints_are_rate_limited_per_ip()
    {
        var client = factory.CreateClient();

        for (var i = 0; i < RateLimitedApiFactory.Limit; i++)
        {
            var allowed = await PostLoginAsync(client, NewEmail(), DefaultPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var rejected = await PostLoginAsync(client, NewEmail(), DefaultPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("rate_limited", await ReadErrorCodeAsync(rejected));
        Assert.NotNull(rejected.Headers.RetryAfter);
    }

    [Fact]
    public async Task Other_endpoints_are_not_rate_limited()
    {
        var client = factory.CreateClient();

        for (var i = 0; i < RateLimitedApiFactory.Limit * 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", Ct)).StatusCode);
        }
    }
}

public sealed class SecurityHeadersTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Theory]
    [InlineData("/health")] // success
    [InlineData("/api/does-not-exist")] // status code pages (404)
    [InlineData("/test/auth/default")] // authentication challenge (401)
    [InlineData("/test/errors/app-conflict")] // exception handler (409)
    [InlineData("/test/errors/unhandled")] // exception handler (500)
    public async Task Api_responses_carry_security_headers(string url)
    {
        var response = await factory.CreateClient().GetAsync(url, Ct);

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'",
            Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }
}
