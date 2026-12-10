using System.Net;
using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

public sealed class ConnectingTripSearchTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private static readonly DateOnly Day = new(2090, 2, 12);
    private static string Url(int origin, int destination) =>
        $"/api/connecting-trips?originCityId={origin}&destinationCityId={destination}&date={Day:yyyy-MM-dd}";

    [Theory]
    [InlineData("originCityId=1&destinationCityId=1&date=2090-02-12")]
    [InlineData("destinationCityId=82&date=2090-02-12")]
    [InlineData("originCityId=0&destinationCityId=2&date=2090-02-12")]
    [InlineData("originCityId=1&destinationCityId=2")]
    [InlineData("originCityId=1&destinationCityId=2&date=9999-12-31")]
    [InlineData("originCityId=1&destinationCityId=2&date=02/12/2090")]
    [InlineData("query.originCityId=61&query.destinationCityId=34&query.date=12%2F12%2F2026&date=2026-12-11")]
    [InlineData("query.originCityId=61&query.destinationCityId=34&query.date=2026-12-12&date=2026-12-11")]
    [InlineData("originCityId=61&destinationCityId=34&date=2026-12-11&date=2026-12-12")]
    [InlineData("originCityId=1&destinationCityId=2&date=2090-02-12&page=0")]
    [InlineData("originCityId=1&destinationCityId=2&date=2090-02-12&size=51")]
    public async Task Invalid_queries_are_400(string query)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/connecting-trips?" + query, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    private async Task<(CompanyTripDto First, CompanyTripDto Second)> Seed(int origin)
    {
        var a = await CompanyAdminAsync(factory);
        var b = await CompanyAdminAsync(factory);
        var fleetA = await CreateFleetAsync(a.Client);
        var fleetB = await CreateFleetAsync(b.Client);
        var first = await CreateTripAsync(a.Client, TripRequest(fleetA.Bus.Id, Day, "20:00", origin, 6, 720, 700.25m));
        var second = await CreateTripAsync(b.Client, TripRequest(fleetB.Bus.Id, Day.AddDays(1), "08:30", 6, origin + 1, 330, 799.75m));
        return (first, second);
    }

    [Fact]
    public async Task Two_companies_overnight_paging_inventory_and_configured_window()
    {
        var (first, second) = await Seed(61);
        await MarkSeatTakenAsync(factory, first.Id, 1, Gender.Female);
        await MarkSeatTakenAsync(factory, second.Id, 1, Gender.Male, TripSeatStatus.Pending);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CloneTrips(db, second.Id, 1);
        using var client = factory.CreateClient();
        var url = Url(61, 62) + "&size=1";
        using var response = await client.GetAsync(url, Ct);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var page1 = await ReadAsync<PagedResult<ConnectingJourneyDto>>(response);
        var page2 = await GetAsync<PagedResult<ConnectingJourneyDto>>(client, url + "&page=2");
        var page3 = await GetAsync<PagedResult<ConnectingJourneyDto>>(client, url + "&page=3");
        Assert.Equal((2, 2, 2), (page1.TotalCount, page2.TotalCount, page3.TotalCount));
        Assert.Empty(page3.Items);
        var rows = new[] { Assert.Single(page1.Items), Assert.Single(page2.Items) };
        Assert.True(rows[0].SecondLeg.TripId.CompareTo(rows[1].SecondLeg.TripId) < 0);
        var row = Assert.Single(rows, r => r.SecondLeg.TripId == second.Id);
        Assert.Equal(first.Id, row.FirstLeg.TripId);
        Assert.NotEqual(row.FirstLeg.CompanyName, row.SecondLeg.CompanyName);
        Assert.Equal((8, 8, 30, 1080, 1500m), (row.FirstLeg.AvailableSeatCount, row.SecondLeg.AvailableSeatCount,
            row.TransferWaitMinutes, row.TotalDurationMinutes, row.TotalPricePerPassenger));
        Assert.Equal(DateTimeKind.Utc, row.FirstLeg.DepartureUtc.Kind);

        using var stricter = factory.WithWebHostBuilder(b => b.UseSetting("ConnectingTrips:MinimumTransferMinutes", "31"));
        Assert.Empty((await GetAsync<PagedResult<ConnectingJourneyDto>>(stricter.CreateClient(), url)).Items);
    }

    [Theory]
    [InlineData(true, 11)]
    [InlineData(false, 13)]
    public async Task Each_leg_requires_active_company_scheduled_trip_and_available_seat(bool firstLeg, int origin)
    {
        var (first, second) = await Seed(origin);
        var target = firstLeg ? first : second;
        var url = Url(origin, origin + 1);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Single((await GetAsync<PagedResult<ConnectingJourneyDto>>(client, url)).Items);
        async Task ExpectEmpty() => Assert.Empty((await GetAsync<PagedResult<ConnectingJourneyDto>>(client, url)).Items);

        await db.Database.ExecuteSqlAsync($"UPDATE Companies SET IsActive=0 WHERE Id=(SELECT CompanyId FROM Trips WHERE Id={target.Id})", Ct);
        await ExpectEmpty();
        await db.Database.ExecuteSqlAsync($"UPDATE Companies SET IsActive=1 WHERE Id=(SELECT CompanyId FROM Trips WHERE Id={target.Id})", Ct);
        await db.Database.ExecuteSqlAsync($"UPDATE Trips SET Status='Cancelled' WHERE Id={target.Id}", Ct);
        await ExpectEmpty();
        await db.Database.ExecuteSqlAsync($"UPDATE Trips SET Status='Scheduled' WHERE Id={target.Id}", Ct);

        foreach (var status in new[] { TripSeatStatus.Pending, TripSeatStatus.Sold })
        {
            await db.TripSeats.Where(s => s.TripId == target.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status), Ct);
            await ExpectEmpty();
        }
        var direct = await GetAsync<PagedResult<TripSummaryDto>>(client,
            $"/api/trips?originCityId={target.OriginCityId}&destinationCityId={target.DestinationCityId}&date={TurkeyTime.ToLocalDate(target.DepartureUtc):yyyy-MM-dd}");
        Assert.Equal(0, Assert.Single(direct.Items).AvailableSeatCount);
        await db.TripSeats.Where(s => s.TripId == target.Id).ExecuteDeleteAsync(Ct);
        await ExpectEmpty();
    }

    [Theory]
    [InlineData(21, 2000, 0)]
    [InlineData(23, 0, 2000)]
    [InlineData(25, 99, 100)]
    public async Task Each_budget_returns_422_without_partial_results(int origin, int firstCopies, int secondCopies)
    {
        var (first, second) = await Seed(origin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CloneTrips(db, first.Id, firstCopies);
        await CloneTrips(db, second.Id, secondCopies);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Url(origin, origin + 1) + "&size=1", Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(ConnectingTripErrors.SearchLimit, await ReadErrorCodeAsync(response));
    }

    private sealed record FixedClock(DateTime UtcNow) : IClock;

    [Fact]
    public async Task First_departure_at_midnight_is_included_until_exact_departure()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var first = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day, "00:00", 71, 6, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day, "01:30", 6, 72, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day.AddDays(1), "00:00", 71, 6, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day.AddDays(1), "01:30", 6, 72, 60));
        foreach (var offset in new[] { -1, 0, 1 })
        {
            using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
                s.AddSingleton<IClock>(new FixedClock(first.DepartureUtc.AddTicks(offset)))));
            using var client = host.CreateClient();
            var page = await GetAsync<PagedResult<ConnectingJourneyDto>>(client, Url(71, 72));
            Assert.Equal(offset < 0 ? 1 : 0, page.TotalCount);
        }
    }

    [Fact]
    public async Task Size_one_finds_valid_connection_after_unmatched_candidates()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day, "07:00", 75, 5, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day, "08:00", 75, 6, 60));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, Day, "09:30", 6, 76, 60));
        using var client = factory.CreateClient();
        var page = await GetAsync<PagedResult<ConnectingJourneyDto>>(client, Url(75, 76) + "&size=1");
        Assert.Equal(6, Assert.Single(page.Items).FirstLeg.DestinationCityId);
    }

    // Set-based fixture in the factory's disposable SQLite database. One available seat per copy.
    private static async Task CloneTrips(AppDbContext db, Guid source, int count)
    {
        if (count == 0) return;
        await db.Database.ExecuteSqlAsync($"""
            WITH RECURSIVE seq(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM seq WHERE n < {count})
            INSERT INTO Trips (Id, CompanyId, BusId, OriginCityId, DestinationCityId, DepartureUtc, ArrivalUtc, Price, Status, CreatedAtUtc)
            SELECT printf('%08X', n) || substr(Id, 9), CompanyId, BusId, OriginCityId, DestinationCityId, DepartureUtc, ArrivalUtc, Price, Status, CreatedAtUtc
            FROM Trips, seq WHERE Id={source}
            """, Ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO TripSeats (Id, TripId, SeatNumber, Row, Column, Status, Version)
            SELECT Id, Id, 1, 1, 1, 'Available', 0 FROM Trips
            WHERE substr(Id, 9)=substr({source}, 9) AND Id <> {source}
            """, Ct);
    }
}
