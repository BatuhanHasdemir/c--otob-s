using System.Net;
using BusTicket.IntegrationTests.Infrastructure;

namespace BusTicket.IntegrationTests.Api;

public sealed class HealthEndpointTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Health_returns_healthy_when_database_is_reachable()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Startup_creates_the_database_as_a_real_file()
    {
        var client = factory.CreateClient();
        await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.True(File.Exists(factory.DatabaseFilePath));
    }
}
