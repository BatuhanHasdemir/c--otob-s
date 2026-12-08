using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>
/// <c>GET /api/trips/connections</c> (phase 12): the routes the search box offers. Each test uses its own cities and
/// reads only the part of the answer about them, so results never mix within the shared database.
/// </summary>
public sealed class TripConnectionTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Each_origin_lists_where_its_trips_go_on_any_day_full_or_not()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id;
        var small = (await CreateFleetAsync(admin.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(1), "08:00", 60, 62, 120));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(2), "08:00", 60, 61, 120));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(3), "08:00", 60, 61, 120)); // same route again
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(90), "08:00", 61, 60, 120)); // months ahead
        var full = await CreateTripAsync(admin.Client, TripRequest(small, InDays(2), "12:00", 63, 64, 120));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        Assert.Equal(
            ["60 → 61, 62", "61 → 60", "63 → 64"],
            await ConnectionsAsync(60, 61, 62, 63, 64));
    }

    [Fact]
    public async Task Cancelled_departed_and_inactive_company_trips_are_left_out()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id;
        var other = await CompanyAdminAsync(factory);
        var otherBus = (await CreateFleetAsync(other.Client)).Bus.Id;
        var cancelled = await CreateTripAsync(admin.Client, TripRequest(bus, InDays(3), "10:00", 65, 66, 120));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(1), "10:00", 65, 67, 120));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(5), "10:00", 68, 65, 120));
        await CreateTripAsync(other.Client, TripRequest(otherBus, InDays(5), "10:00", 65, 69, 120));
        await CancelTripAsync(admin.Client, cancelled.Id);
        await DeactivateAsync(other.CompanyId);

        Assert.Equal(["65 → 67", "68 → 65"], await ConnectionsAsync(65, 66, 67, 68, 69));

        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            // The trip to 67 has left, and 65 has no other trip: it is no longer an origin.
            Assert.Equal(["68 → 65"], await ConnectionsAsync(65, 66, 67, 68, 69));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Every_listed_route_has_a_day_the_search_finds()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id;
        var trip = await CreateTripAsync(admin.Client, TripRequest(bus, InDays(4), "16:45", 70, 71, 120));

        Assert.Equal(["70 → 71"], await ConnectionsAsync(70, 71));
        var day = TurkeyTime.ToLocalDate(trip.DepartureUtc);
        var found = await GetAsync<PagedResult<TripSummaryDto>>(
            factory.CreateClient(), $"/api/trips?originCityId=70&destinationCityId=71&date={day:yyyy-MM-dd}");
        Assert.Equal(trip.Id, Assert.Single(found.Items).TripId);
    }

    [Fact]
    public async Task The_answer_needs_no_sign_in()
    {
        var response = await factory.CreateClient().GetAsync("/api/trips/connections", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>The answer's routes between the given cities only, as "origin → destinations" in the answer's order.</summary>
    private async Task<List<string>> ConnectionsAsync(params int[] cities)
    {
        var connections = await GetAsync<List<RouteConnectionDto>>(factory.CreateClient(), "/api/trips/connections");
        return connections
            .Where(c => cities.Contains(c.OriginCityId))
            .Select(c => (c.OriginCityId, Destinations: c.DestinationCityIds.Where(cities.Contains).ToList()))
            .Where(c => c.Destinations.Count > 0)
            .Select(c => $"{c.OriginCityId} → {string.Join(", ", c.Destinations)}")
            .ToList();
    }

    private async Task DeactivateAsync(Guid companyId)
    {
        var platform = await PlatformAdminClientAsync(factory);
        var company = await GetAsync<CompanyDto>(platform, $"/api/admin/companies/{companyId}");
        var response = await platform.PutAsJsonAsync(
            $"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
