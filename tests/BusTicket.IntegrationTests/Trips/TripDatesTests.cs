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
/// <c>GET /api/trips/dates</c> (phase 10): the days a route can be booked on. Each test uses its own route so results
/// never mix within the shared database.
/// </summary>
public sealed class TripDatesTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Days_with_trips_list_the_count_lowest_fare_and_free_seats()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4)); // 12 seats
        var morning = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(3), "08:00", 20, 21, 120, 600m));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(3), "20:00", 20, 21, 120, 450.50m));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(5), "10:00", 20, 21, 120, 700m));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(4), "10:00", 21, 20, 120, 300m)); // opposite way
        await MarkSeatTakenAsync(factory, morning.Id, 1, Gender.Female);

        var dates = await DatesAsync(20, 21);

        Assert.Equal(
            [new TripDateDto(InDays(3), 2, 450.50m, 23), new TripDateDto(InDays(5), 1, 700m, 12)],
            dates);
    }

    [Fact]
    public async Task Every_listed_day_matches_what_the_search_lists()
    {
        var first = await CompanyAdminAsync(factory);
        var firstBus = (await CreateFleetAsync(first.Client)).Bus.Id;
        var second = await CompanyAdminAsync(factory);
        var secondBus = (await CreateFleetAsync(second.Client)).Bus.Id;
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(2), "07:00", 22, 23, 180, 520m));
        await CreateTripAsync(second.Client, TripRequest(secondBus, InDays(2), "07:00", 22, 23, 180, 480m));
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(2), "13:00", 22, 23, 180, 610m));
        await CreateTripAsync(second.Client, TripRequest(secondBus, InDays(6), "18:00", 22, 23, 180, 555m));
        await CreateTripAsync(first.Client, TripRequest(firstBus, InDays(9), "09:30", 22, 23, 180, 499.99m));

        var dates = await DatesAsync(22, 23);

        Assert.Equal([InDays(2), InDays(6), InDays(9)], dates.Select(d => d.Date));
        foreach (var date in dates)
        {
            var search = await GetAsync<PagedResult<TripSummaryDto>>(
                factory.CreateClient(), $"/api/trips?originCityId=22&destinationCityId=23&date={date.Date:yyyy-MM-dd}");
            Assert.Equal(search.TotalCount, date.TripCount);
            Assert.Equal(search.Items.Min(t => t.Price), date.LowestPrice);
            Assert.Equal(search.Items.Sum(t => t.AvailableSeatCount), date.AvailableSeatCount);
        }

        Assert.Equal((3, 480m), (dates[0].TripCount, dates[0].LowestPrice)); // both companies count
    }

    [Fact]
    public async Task Days_are_istanbul_calendar_days()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        // 00:30 in Istanbul is 21:30 UTC the evening before: grouped by UTC these two would fall on different days.
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(7), "00:30", 24, 25, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(7), "23:30", 24, 25, 60));

        var day = Assert.Single(await DatesAsync(24, 25));

        Assert.Equal((InDays(7), 2), (day.Date, day.TripCount));
        Assert.NotEqual(
            TurkeyTime.ToUtc(InDays(7), new TimeOnly(0, 30)).Date,
            TurkeyTime.ToUtc(InDays(7), new TimeOnly(23, 30)).Date);
    }

    [Fact]
    public async Task The_range_is_thirty_days_from_today_unless_the_caller_moves_it()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(29), "10:00", 26, 27, 120));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(30), "10:00", 26, 27, 120));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(45), "10:00", 26, 27, 120));

        Assert.Equal([InDays(29)], (await DatesAsync(26, 27)).Select(d => d.Date));
        Assert.Equal([InDays(30)], (await DatesAsync(26, 27, $"&from={InDays(30):yyyy-MM-dd}&days=1")).Select(d => d.Date));
        Assert.Equal(
            [InDays(29), InDays(30), InDays(45)],
            (await DatesAsync(26, 27, $"&days={ContractLimits.TripDatesMaxDays}")).Select(d => d.Date));
    }

    [Fact]
    public async Task A_day_whose_trips_are_full_is_listed_with_no_free_seats()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(1)); // 3 seats
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(4), "10:00", 28, 29, 120));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, trip.Id, seat, Gender.Male);
        }

        Assert.Equal([new TripDateDto(InDays(4), 1, 750m, 0)], await DatesAsync(28, 29));
    }

    [Fact]
    public async Task Cancelled_and_departed_trips_are_left_out()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "10:00", 30, 31, 120));
        var cancelled = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(3), "10:00", 30, 31, 120));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(5), "10:00", 30, 31, 120));
        await CancelTripAsync(admin.Client, cancelled.Id);

        Assert.Equal([InDays(1), InDays(5)], (await DatesAsync(30, 31)).Select(d => d.Date));

        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            // The range still starts at the real today, so only the departure rule can drop the first trip.
            var dates = await DatesAsync(30, 31, $"&from={TodayInTurkey:yyyy-MM-dd}");
            Assert.Equal([InDays(5)], dates.Select(d => d.Date));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Trips_of_an_inactive_company_are_left_out()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8), "10:00", 32, 33, 120));
        Assert.Single(await DatesAsync(32, 33));

        var platform = await PlatformAdminClientAsync(factory);
        var company = await GetAsync<CompanyDto>(platform, $"/api/admin/companies/{admin.CompanyId}");
        await platform.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);

        Assert.Empty(await DatesAsync(32, 33));
    }

    [Theory]
    [InlineData("originCityId=34&destinationCityId=34")]
    [InlineData("originCityId=34")]
    [InlineData("originCityId=0&destinationCityId=6")]
    [InlineData("originCityId=34&destinationCityId=82")]
    [InlineData("originCityId=34&destinationCityId=6&days=0")]
    [InlineData("originCityId=34&destinationCityId=6&days=61")]
    [InlineData("originCityId=34&destinationCityId=6&from=1999-12-31")]
    [InlineData("originCityId=34&destinationCityId=6&from=9999-12-31")]
    [InlineData("originCityId=34&destinationCityId=6&from=yarin")]
    public async Task Invalid_query_is_400(string query)
    {
        var response = await factory.CreateClient().GetAsync($"/api/trips/dates?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task A_route_without_trips_has_no_days()
    {
        Assert.Empty(await DatesAsync(34, 35));
    }

    private async Task<List<TripDateDto>> DatesAsync(int origin, int destination, string extra = "") =>
        await GetAsync<List<TripDateDto>>(
            factory.CreateClient(), $"/api/trips/dates?originCityId={origin}&destinationCityId={destination}{extra}");
}
