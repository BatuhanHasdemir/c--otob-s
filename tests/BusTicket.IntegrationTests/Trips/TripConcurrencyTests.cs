using System.Net;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>
/// The conflict check and the insert run in one BEGIN IMMEDIATE transaction, so concurrent requests
/// for the same bus cannot both see "no conflict" and both insert overlapping trips.
/// </summary>
public sealed class TripConcurrencyTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Parallel_identical_bulk_requests_create_the_schedule_once_and_never_500()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusTwo(10));
        var request = BulkRequest(fleet.Bus.Id, InDays(30), InDays(50), Enum.GetValues<DayOfWeek>());

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostBulkAsync(admin.Client, request)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(21, (await LoadTripsOfBusAsync(factory, fleet.Bus.Id)).Count);
    }
}
