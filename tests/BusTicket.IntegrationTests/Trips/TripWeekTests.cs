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
/// <c>GET /api/trips/routes</c> and <c>GET /api/trips/offers</c> (phase 11): this week's destinations of an origin and a
/// route's price list per company, for the home page's map. Each test uses its own origin so results never mix within
/// the shared database. Trips are put on tomorrow and later, so the time of day the tests run at does not matter.
/// </summary>
public sealed class TripWeekTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Routes_list_each_destination_with_a_free_seat_cheapest_first()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id; // 9 seats
        var small = (await CreateFleetAsync(admin.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        var dearer = await CreateTripAsync(admin.Client, TripRequest(bus, InDays(1), "08:00", 40, 41, 120, 600m));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(2), "08:00", 40, 41, 120, 450m) with { ListPrice = 500m });
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(3), "08:00", 40, 42, 120, 300m));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(4), "08:00", 41, 40, 120, 100m)); // the other way
        var full = await CreateTripAsync(admin.Client, TripRequest(small, InDays(2), "12:00", 40, 43, 120, 200m));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        await MarkSeatTakenAsync(factory, dearer.Id, 1, Gender.Male);

        var week = await RoutesAsync(40);

        Assert.Equal(
            [
                new RouteOfferDto(42, "Konya", 1, 9, 300m, null, 0),
                new RouteOfferDto(41, "Kocaeli", 2, 17, 450m, 500m, 1),
            ],
            week.Items);
    }

    [Fact]
    public async Task The_week_is_today_and_the_six_days_after_it()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id;
        // 23:30 on the sixth day is still inside; 00:30 on the seventh is outside, although in UTC it is the sixth.
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(6), "23:30", 44, 45, 30));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(7), "00:30", 44, 46, 30));

        var week = await RoutesAsync(44);

        Assert.Equal((TodayInTurkey, InDays(ContractLimits.TripWeekDays - 1)), (week.From, week.To));
        Assert.Equal([45], week.Items.Select(r => r.DestinationCityId));
        Assert.Equal(InDays(6), DateOnly.FromDateTime(TurkeyTime.ToUtc(InDays(7), new TimeOnly(0, 30))));
    }

    [Fact]
    public async Task Cancelled_departed_and_inactive_company_trips_are_left_out()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = (await CreateFleetAsync(admin.Client)).Bus.Id;
        var other = await CompanyAdminAsync(factory);
        var otherBus = (await CreateFleetAsync(other.Client)).Bus.Id;
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(1), "10:00", 47, 48, 120));
        var cancelled = await CreateTripAsync(admin.Client, TripRequest(bus, InDays(3), "10:00", 47, 49, 120));
        await CreateTripAsync(admin.Client, TripRequest(bus, InDays(5), "10:00", 47, 50, 120));
        await CreateTripAsync(other.Client, TripRequest(otherBus, InDays(5), "10:00", 47, 51, 120));
        await CancelTripAsync(admin.Client, cancelled.Id);
        await DeactivateAsync(other.CompanyId);

        Assert.Equal([48, 50], (await RoutesAsync(47)).Items.Select(r => r.DestinationCityId).Order());

        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            // The first trip has left; the week moved with the clock, so the fifth day is still inside.
            Assert.Equal([50], (await RoutesAsync(47)).Items.Select(r => r.DestinationCityId));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Offers_list_each_company_with_its_cheapest_trip()
    {
        var first = await CompanyAdminAsync(factory);
        var firstBus = (await CreateFleetAsync(first.Client)).Bus.Id; // 9 seats
        var second = await CompanyAdminAsync(factory);
        var secondBus = (await CreateFleetAsync(second.Client)).Bus.Id;
        var secondSmall = (await CreateFleetAsync(second.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(2), "09:00", 52, 53, 120, 700m));
        var cheapest = await CreateTripAsync(
            first.Client, TripRequest(firstBus, InDays(4), "09:00", 52, 53, 120, 650m) with { ListPrice = 800m });
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(5), "09:00", 52, 53, 120, 650m)); // same fare, later
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(6), "09:00", 52, 54, 120, 100m)); // another route
        await CreateTripAsync(second.Client, TripRequest(secondBus, InDays(3), "11:00", 52, 53, 120, 600m));
        var full = await CreateTripAsync(second.Client, TripRequest(secondSmall, InDays(3), "15:00", 52, 53, 120, 500m));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Male);
        }

        var week = await OffersAsync(52, 53);

        Assert.Equal((TodayInTurkey, InDays(6)), (week.From, week.To));
        Assert.Equal(
            [
                new CompanyOfferDto(await CompanyNameAsync(second.CompanyId), 1, 9, 600m, null, TripUtc(InDays(3), "11:00"), 0),
                new CompanyOfferDto(await CompanyNameAsync(first.CompanyId), 3, 27, 650m, 800m, cheapest.DepartureUtc, 1),
            ],
            week.Items);
    }

    [Fact]
    public async Task Offers_and_routes_agree_with_the_search()
    {
        var first = await CompanyAdminAsync(factory);
        var firstBus = (await CreateFleetAsync(first.Client)).Bus.Id;
        var second = await CompanyAdminAsync(factory);
        var secondBus = (await CreateFleetAsync(second.Client)).Bus.Id;
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(1), "07:00", 55, 56, 120, 420m) with { ListPrice = 480m });
        await CreateTripAsync(second.Client, TripRequest(secondBus, InDays(1), "13:00", 55, 56, 120, 410m));
        await CreateTripAsync(second.Client, TripRequest(secondBus, InDays(4), "13:00", 55, 56, 120, 390m) with { ListPrice = 450m });

        var route = Assert.Single((await RoutesAsync(55)).Items);
        var offers = (await OffersAsync(55, 56)).Items;
        var search = new List<TripSummaryDto>();
        for (var day = 0; day < ContractLimits.TripWeekDays; day++)
        {
            search.AddRange((await GetAsync<PagedResult<TripSummaryDto>>(
                factory.CreateClient(), $"/api/trips?originCityId=55&destinationCityId=56&date={InDays(day):yyyy-MM-dd}")).Items);
        }

        Assert.Equal(search.Count, route.TripCount);
        Assert.Equal(search.Sum(t => t.AvailableSeatCount), route.AvailableSeatCount);
        Assert.Equal((390m, 450m, 2), (route.LowestPrice, route.ListPrice, route.DiscountedTripCount));
        Assert.Equal(route.TripCount, offers.Sum(o => o.TripCount));
        Assert.Equal(route.LowestPrice, offers[0].LowestPrice);
        Assert.Equal(
            search.GroupBy(t => t.CompanyName).Select(g => (g.Key, g.Min(t => t.Price))).OrderBy(x => x.Item2),
            offers.Select(o => (o.CompanyName, o.LowestPrice)));
    }

    [Fact]
    public async Task An_origin_without_trips_this_week_has_no_routes_or_offers()
    {
        Assert.Empty((await RoutesAsync(57)).Items);
        Assert.Empty((await OffersAsync(57, 58)).Items);
    }

    [Theory]
    [InlineData("routes", "")]
    [InlineData("routes", "originCityId=0")]
    [InlineData("routes", "originCityId=82")]
    [InlineData("routes", "originCityId=istanbul")]
    [InlineData("offers", "originCityId=34")]
    [InlineData("offers", "destinationCityId=6")]
    [InlineData("offers", "originCityId=34&destinationCityId=34")]
    [InlineData("offers", "originCityId=34&destinationCityId=82")]
    public async Task Invalid_query_is_400(string endpoint, string query)
    {
        var response = await factory.CreateClient().GetAsync($"/api/trips/{endpoint}?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    private Task<TripWeekDto<RouteOfferDto>> RoutesAsync(int origin) =>
        GetAsync<TripWeekDto<RouteOfferDto>>(factory.CreateClient(), $"/api/trips/routes?originCityId={origin}");

    private Task<TripWeekDto<CompanyOfferDto>> OffersAsync(int origin, int destination) =>
        GetAsync<TripWeekDto<CompanyOfferDto>>(
            factory.CreateClient(), $"/api/trips/offers?originCityId={origin}&destinationCityId={destination}");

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

    private static DateTime TripUtc(DateOnly day, string time) =>
        TurkeyTime.ToUtc(day, TimeOnly.ParseExact(time, "HH:mm", System.Globalization.CultureInfo.InvariantCulture));
}
