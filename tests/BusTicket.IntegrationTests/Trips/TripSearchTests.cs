using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>PLAN.md §5.6. Each test uses its own route so results never mix within the shared database.</summary>
public sealed class TripSearchTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Search_returns_the_istanbul_calendar_day_sorted_by_departure()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var day = InDays(15);
        var lateEvening = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, day, "23:30", 1, 2, 20));
        var midnight = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, day, "00:00", 1, 2, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, day.AddDays(1), "00:00", 1, 2, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, day.AddDays(-1), "22:00", 1, 2, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, day, "12:00", 2, 1, 60)); // opposite direction

        var result = await SearchAsync(1, 2, day);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal([midnight.Id, lateEvening.Id], result.Items.Select(t => t.TripId));
    }

    [Fact]
    public async Task Result_shows_company_cities_price_and_free_seats()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(15), "09:15", 3, 4, 200, 499.90m));
        await MarkSeatTakenAsync(factory, trip.Id, 5, Gender.Male);
        var companyName = (await PlatformCompanyAsync(admin.CompanyId)).Name;

        var item = Assert.Single((await SearchAsync(3, 4, InDays(15))).Items);

        Assert.Equal(
            new TripSummaryDto(trip.Id, companyName, 3, "Afyonkarahisar", 4, "Ağrı", trip.DepartureUtc, trip.ArrivalUtc, 499.90m, null, 11, 12),
            item);
    }

    [Fact]
    public async Task Search_is_paged()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        foreach (var time in new[] { "08:00", "12:00", "16:00" })
        {
            await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(15), time, 5, 7, 120));
        }

        var page2 = await SearchAsync(5, 7, InDays(15), page: 2, size: 2);

        Assert.Equal((3, 2, 2), (page2.TotalCount, page2.Page, page2.Size));
        Assert.Equal(TurkeyTime.ToUtc(InDays(15), new TimeOnly(16, 0)), Assert.Single(page2.Items).DepartureUtc);
    }

    [Fact]
    public async Task Departed_trips_are_not_offered()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "10:00", 8, 9, 120));

        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            Assert.Empty((await SearchAsync(8, 9, InDays(1))).Items);
            Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/trips/{trip.Id}/seats", Ct)).StatusCode);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Single((await SearchAsync(8, 9, InDays(1))).Items);
    }

    [Fact]
    public async Task Trips_of_an_inactive_company_are_hidden()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(15), "10:00", 10, 11, 120));
        Assert.Single((await SearchAsync(10, 11, InDays(15))).Items);

        var platform = await PlatformAdminClientAsync(factory);
        var company = await PlatformCompanyAsync(admin.CompanyId);
        await platform.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);

        Assert.Empty((await SearchAsync(10, 11, InDays(15))).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/trips/{trip.Id}/seats", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("originCityId=34&destinationCityId=34&date=2099-01-01")]
    [InlineData("originCityId=34&destinationCityId=6")]
    [InlineData("originCityId=34&destinationCityId=6&date=2099-01-01&size=51")]
    [InlineData("originCityId=0&destinationCityId=6&date=2099-01-01")]
    [InlineData("originCityId=34&destinationCityId=6&date=9999-12-31")] // no next day to end at: was a 500
    public async Task Invalid_search_is_400(string query)
    {
        var response = await factory.CreateClient().GetAsync($"/api/trips?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    private async Task<PagedResult<TripSummaryDto>> SearchAsync(int origin, int destination, DateOnly date, int page = 1, int size = 20) =>
        await GetAsync<PagedResult<TripSummaryDto>>(
            factory.CreateClient(),
            $"/api/trips?originCityId={origin}&destinationCityId={destination}&date={date:yyyy-MM-dd}&page={page}&size={size}");

    private async Task<CompanyDto> PlatformCompanyAsync(Guid companyId) =>
        await GetAsync<CompanyDto>(await PlatformAdminClientAsync(factory), $"/api/admin/companies/{companyId}");
}
