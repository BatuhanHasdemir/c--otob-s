using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Bookings;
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
/// <c>GET /api/trips/highlights</c> and <c>GET /api/refund-policy</c> (phase 15), anonymously over real HTTP. The
/// highlights sum up every trip on sale, so this class keeps its database to itself and puts all its trips in one test;
/// how the rows are ranked is unit tested (TripHighlightsTests). Trips start tomorrow, so the time of day the test runs
/// at does not matter.
/// </summary>
public sealed class TripHighlightsApiTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Highlights_sum_up_the_bookable_trips_with_a_free_seat()
    {
        var anadolu = await CompanyAdminAsync(factory);
        var anadoluBus = (await CreateFleetAsync(anadolu.Client)).Bus.Id; // 9 seats
        var ege = await CompanyAdminAsync(factory);
        var egeBus = (await CreateFleetAsync(ege.Client)).Bus.Id;
        var egeSmall = (await CreateFleetAsync(ege.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        var closed = await CompanyAdminAsync(factory);
        var closedBus = (await CreateFleetAsync(closed.Client)).Bus.Id;

        var best = await CreateTripAsync(
            anadolu.Client, TripRequest(anadoluBus, InDays(1), "08:00", 40, 41, 120, 600m) with { ListPrice = 750m });
        await CreateTripAsync(anadolu.Client, TripRequest(anadoluBus, InDays(2), "08:00", 40, 41, 120, 600m));
        await CreateTripAsync(
            anadolu.Client, TripRequest(anadoluBus, InDays(3), "08:00", 40, 41, 120, 600m) with { ListPrice = 700m });
        await CreateTripAsync(anadolu.Client, TripRequest(anadoluBus, InDays(2), "14:00", 41, 40, 120, 500m));
        var cancelled = await CreateTripAsync(anadolu.Client, TripRequest(anadoluBus, InDays(4), "08:00", 40, 43, 120, 300m));
        await CreateTripAsync(ege.Client, TripRequest(egeBus, InDays(2), "10:00", 40, 41, 120, 550m) with { ListPrice = 600m });
        var full = await CreateTripAsync(
            ege.Client, TripRequest(egeSmall, InDays(1), "12:00", 40, 42, 120, 100m) with { ListPrice = 200m });
        await CreateTripAsync(closed.Client, TripRequest(closedBus, InDays(1), "08:00", 40, 44, 120, 50m));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        await CancelTripAsync(anadolu.Client, cancelled.Id);
        await DeactivateAsync(closed.CompanyId);
        var anadoluName = await CompanyNameAsync(anadolu.CompanyId);
        var egeName = await CompanyNameAsync(ege.CompanyId);

        var highlights = await HighlightsAsync();

        Assert.Equal(new TripHighlightStatsDto(2, 2, 2, 5, 3), highlights.Stats);
        Assert.Equal(
            [
                new TripDealDto(anadoluName, 40, "Kırşehir", 41, "Kocaeli", 600m, 750m, 2, InDays(1), InDays(3)),
                new TripDealDto(egeName, 40, "Kırşehir", 41, "Kocaeli", 550m, 600m, 1, InDays(2), InDays(2)),
            ],
            highlights.Deals);
        Assert.Equal(
            [(40, 41, 4, 2, 550m, (decimal?)600m, InDays(2)), (41, 40, 1, 1, 500m, null, InDays(2))],
            highlights.PopularRoutes.Select(r =>
                (r.OriginCityId, r.DestinationCityId, r.TripCount, r.CompanyCount, r.LowestPrice, r.ListPrice, r.LowestPriceDate)));
        Assert.Equal([(40, 4, 1), (41, 1, 1)], highlights.BusiestCities.Select(c => (c.CityId, c.TripCount, c.DestinationCount)));
        Assert.Equal(
            [new CompanyHighlightDto(anadoluName, 4, 2, 2, 500m), new CompanyHighlightDto(egeName, 1, 1, 2, 550m)],
            highlights.Companies);
        Assert.Equal(
            [(40, 1, 500m, (decimal?)null, 41, InDays(2)), (41, 1, 550m, 600m, 40, InDays(2))],
            highlights.Destinations.Select(d =>
                (d.CityId, d.OriginCount, d.LowestPrice, d.ListPrice, d.LowestPriceOriginCityId, d.LowestPriceDate)));

        // Once the best deal's bus has left, the company's deal on that route is its remaining discounted trip.
        factory.Clock.TravelTo(best.DepartureUtc, TimeSpan.FromMinutes(-1));
        try
        {
            var later = await HighlightsAsync();

            Assert.Equal(4, later.Stats.TripCount);
            Assert.Equal(
                [(anadoluName, 600m, 700m, 1, InDays(3)), (egeName, 550m, 600m, 1, InDays(2))],
                later.Deals.Select(d => (d.CompanyName, d.Price, d.ListPrice, d.TripCount, d.Date)));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task The_refund_policy_is_public_and_lists_the_configured_tiers()
    {
        var policy = await GetAsync<RefundPolicyDto>(factory.CreateClient(), "/api/refund-policy");

        Assert.Equal([new RefundTierDto(12, 90), new RefundTierDto(2, 50)], policy.Tiers);
    }

    private Task<TripHighlightsDto> HighlightsAsync() =>
        GetAsync<TripHighlightsDto>(factory.CreateClient(), "/api/trips/highlights");

    private async Task<string> CompanyNameAsync(Guid companyId)
    {
        var platform = await PlatformAdminClientAsync(factory);
        return (await GetAsync<CompanyDto>(platform, $"/api/admin/companies/{companyId}")).Name;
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
